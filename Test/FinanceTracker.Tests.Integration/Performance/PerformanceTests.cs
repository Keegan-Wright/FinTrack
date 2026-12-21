using System.Diagnostics;
using FinanceTracker.Client.Api;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Integration.Ui;
using Microsoft.Playwright;
using ScreenSize = FinanceTracker.Tests.Integration.Ui.ScreenSize;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// Times what each page asks the server for, and each page in a browser, against a user with years of history, see
/// <see cref="PerformanceUser"/>. Explicit, so it only runs when asked for, to compare a change with before it.
/// <code>
/// FINTRACK_PERF_TRANSACTIONS=10000 dotnet run -c Release --project Test/FinanceTracker.Tests.Integration -- \
///   --treenode-filter '/*/*/PerformanceTests/Pages_AreTimed'
/// </code>
/// The report is written to the repository's <c>TestResults</c>. With <c>FINTRACK_PERF_PROFILE=true</c> each page's
/// CPU is profiled too, see <see cref="BrowserProfile"/>. With <c>FINTRACK_PERF_IMAGE</c> naming a built Docker image,
/// e.g. one with <c>--build-arg FINTRACK_WASM_AOT=true</c>, the pages are timed on it, see
/// <see cref="PerformanceImage"/>. The calls are always timed on the tests' app.
/// </summary>
public class PerformanceTests : UiTestBase
{
    private const string ReportFolder = "TestResults";

    [Test]
    [Explicit]
    public async Task Pages_AreTimed()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await PerformanceUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        HttpClient http = ApiFor(user).Get<IHttpClientFactory>().CreateClient(ApiClientRegistration.HttpClientName);
        List<PerformanceResult> results = [];
        List<PageTiming> pages = [];
        List<PageProfile> profiles = [];
        string folder = Path.Combine(RepositoryFolder.Root(), ReportFolder);
        Directory.CreateDirectory(folder);
        string stamp = $"{DateTime.Now:yyyyMMdd-HHmmss}";

        // Act
        foreach (PerformanceCall call in Calls(NowFor(user)))
        {
            results.Add(await TimeAsync(http, call));
        }

        // The pages on a built image when one's named, e.g. to compare the browser app compiled ahead of time
        await using PerformanceImage? image = PerformanceSettings.Image is { } imageName
            ? await PerformanceImage.StartAsync(imageName, App, CancellationToken)
            : null;

        IPage page = await OpenAsync(ScreenSize.Desktop, user, address: image?.Address);
        ICDPSession cdp = await page.Context.NewCDPSessionAsync(page);

        await cdp.SendAsync("Emulation.setCPUThrottlingRate",
            new Dictionary<string, object> { ["rate"] = PerformanceSettings.CpuSlowdown });

        foreach ((string name, string path) in Pages)
        {
            pages.Add(await TimePageAsync(page, name, path));

            if (PerformanceSettings.Profile)
            {
                string file = Path.Combine(folder, $"performance-{stamp}-{name.Replace(' ', '-')}.cpuprofile");
                profiles.Add(await ProfilePageAsync(page, cdp, name, path, file));
            }
        }

        // Assert, only that everything was timed, what it took is for the report
        await File.WriteAllTextAsync(Path.Combine(folder, $"performance-{stamp}.md"),
            PerformanceReport.Write(results, pages, profiles, PerformanceSettings.Transactions,
                PerformanceSettings.Runs,
                PerformanceSettings.CpuSlowdown, PerformanceSettings.Image));

        await Assert.That(results).Count().IsEqualTo(Calls(NowFor(user)).Count);
        await Assert.That(pages).Count().IsEqualTo(Pages.Count);
    }

    /// <summary>
    /// The pages, each opened afresh and timed until everything on it has loaded.
    /// </summary>
    private static readonly List<(string Name, string Path)> Pages =
    [
        ("Dashboard", "/"),
        ("Transactions", "/Transactions"),
        ("Accounts", "/Accounts"),
        ("Budgets", "/Budgets"),
        ("Bills", "/Bills"),
        ("Reports", "/Reports"),
        ("Net worth", "/NetWorth"),
        ("Calendar", "/Calendar"),
        ("Savings goals", "/SavingsGoals"),
        ("Debts", "/Debts")
    ];

    /// <summary>
    /// What the heaviest pages ask the server for, as their API clients do.
    /// </summary>
    private static List<PerformanceCall> Calls(DateTime now)
    {
        DateTime monthStart = new(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        string from = Iso(monthStart);
        string to = Iso(now);
        object everything = new { };
        object thisMonth = new { fromDate = monthStart, toDate = now };
        object thisYear = new { fromDate = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc), toDate = now };

        return
        [
            Get("Dashboard", "This month's totals", $"{ApiRoutes.Dashboard}/spent?from={from}&to={to}"),
            Get("Dashboard", "Upcoming payments", $"{ApiRoutes.Dashboard}/upcoming-payments?count=8"),
            Get("Dashboard", "Accounts with their newest transaction", $"{ApiRoutes.Accounts}?transactions=1"),
            Post("Dashboard", "This month's transactions, for the charts", $"{ApiRoutes.Transactions}/search",
                thisMonth),
            Get("Dashboard", "Budgets this month", $"{ApiRoutes.Budgets}/month/{now.Year}/{now.Month}"),
            Get("Dashboard", "Net worth from this month", $"{ApiRoutes.NetWorth}?from={now:yyyy-MM}-01"),
            Get("Dashboard", "Savings goals", ApiRoutes.SavingsGoals),
            Post("Transactions", "Every transaction (no filters)", $"{ApiRoutes.Transactions}/search", everything),
            Post("Transactions", "Last 3 months' transactions", $"{ApiRoutes.Transactions}/search",
                new { fromDate = monthStart.AddMonths(-2), toDate = now }),
            Get("Transactions", "Filter list, types", $"{ApiRoutes.Transactions}/filters/types"),
            Get("Transactions", "Filter list, categories", $"{ApiRoutes.Transactions}/filters/categories"),
            Get("Transactions", "Filter list, tags", $"{ApiRoutes.Transactions}/filters/tags"),
            Get("Transactions", "Filter list, accounts", $"{ApiRoutes.Transactions}/filters/accounts"),
            Get("Accounts", "Accounts with their newest 10 transactions", $"{ApiRoutes.Accounts}?transactions=10"),
            Get("Accounts", "Balance histories", $"{ApiRoutes.NetWorth}/accounts"),
            Get("Net worth", "All of it", ApiRoutes.NetWorth),
            Get("Bills", "This month", $"{ApiRoutes.Bills}/month/{now.Year}/{now.Month}"),
            Post("Reports", "By tag, this year", $"{ApiRoutes.Reports}/category-breakdown", thisYear),
            Post("Reports", "By tag, everything", $"{ApiRoutes.Reports}/category-breakdown", everything),
            Get("Calendar", "This month", $"{ApiRoutes.Calendar}/{now.Year}/{now.Month}")
        ];
    }

    private static string Iso(DateTime time) => Uri.EscapeDataString(time.ToString("O"));

    private static PerformanceCall Get(string group, string name, string path) => new(group, name, path, null);

    private static PerformanceCall Post(string group, string name, string path, object body) =>
        new(group, name, path, body);

    /// <summary>
    /// Times a call, reading the whole response.
    /// </summary>
    private async Task<PerformanceResult> TimeAsync(HttpClient http, PerformanceCall call)
    {
        List<TimeSpan> times = [];
        long bytes = 0;

        for (int run = 0; run <= PerformanceSettings.Runs; run++)
        {
            Stopwatch watch = Stopwatch.StartNew();

            using HttpResponseMessage response = call.Body is null
                ? await http.GetAsync(call.Path, CancellationToken)
                : await http.PostAsJsonAsync(call.Path, call.Body, CancellationToken);

            byte[] content = await response.Content.ReadAsByteArrayAsync(CancellationToken);
            watch.Stop();
            response.EnsureSuccessStatusCode();
            bytes = content.LongLength;

            // The first warms up
            if (run > 0)
            {
                times.Add(watch.Elapsed);
            }
        }

        return Summarise(call.Group, call.Name, times, bytes);
    }

    /// <summary>
    /// Times a page from asking for it until it's shown, until it runs in the browser and until nothing on it is
    /// loading. Each is read from the browser's own clock, which starts when the page is asked for.
    /// </summary>
    private static async Task<PageTiming> TimePageAsync(IPage page, string name, string path)
    {
        List<TimeSpan> shown = [];
        List<TimeSpan> interactive = [];
        List<TimeSpan> loaded = [];

        for (int run = 0; run <= PerformanceSettings.Runs; run++)
        {
            await page.GotoAsync(path);
            await WaitUntilInteractiveAsync(page);
            TimeSpan interactiveAt = await BrowserClockAsync(page);
            await WaitUntilLoadedAsync(page);
            TimeSpan loadedAt = await BrowserClockAsync(page);
            TimeSpan shownAt = TimeSpan.FromMilliseconds(await page.EvaluateAsync<double>(FirstPaintScript));

            // The first warms up
            if (run > 0)
            {
                shown.Add(shownAt);
                interactive.Add(interactiveAt);
                loaded.Add(loadedAt);
            }
        }

        return new PageTiming(name, Median(shown), Median(interactive), Median(loaded), loaded.Max());
    }

    /// <summary>
    /// Loads a page once more with its CPU profiled, until nothing on it is loading.
    /// </summary>
    private static async Task<PageProfile> ProfilePageAsync(IPage page, ICDPSession cdp, string name, string path,
        string file)
    {
        await BrowserProfile.StartAsync(cdp);
        await page.GotoAsync(path);
        await WaitUntilInteractiveAsync(page);
        await WaitUntilLoadedAsync(page);

        return await BrowserProfile.StopAsync(cdp, name, file);
    }

    /// <summary>
    /// When the page was first painted with something on it, or 0 where the browser didn't record it.
    /// </summary>
    private const string FirstPaintScript =
        "() => performance.getEntriesByName('first-contentful-paint')[0]?.startTime ?? 0";

    private static async Task<TimeSpan> BrowserClockAsync(IPage page) =>
        TimeSpan.FromMilliseconds(await page.EvaluateAsync<double>("() => performance.now()"));

    private static TimeSpan Median(List<TimeSpan> times) => times.Order().ToList()[times.Count / 2];

    private static PerformanceResult Summarise(string group, string name, List<TimeSpan> times, long? bytes)
    {
        return new PerformanceResult(group, name, Median(times), times.Max(), bytes);
    }
}
