using System.Diagnostics;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Integration.Ui;
using Microsoft.Playwright;
using ScreenSize = FinanceTracker.Tests.Integration.Ui.ScreenSize;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// Measures a normal session in the app for a user with a long, busy history, see <see cref="HeavyUser"/>. Each step
/// is timed in the browser, with the app's CPU, memory and database time for it. Explicit, so it only runs when asked
/// for.
/// <code>
/// FINTRACK_PERF_IMAGE=fintrack:perf dotnet run -c Release --project Test/FinanceTracker.Tests.Integration -- \
///   --treenode-filter '/*/*/SessionTests/Session_IsMeasured'
/// </code>
/// The report and each step's <c>.cpuprofile</c> are written to the repository's <c>TestResults</c>.
/// </summary>
public class SessionTests : UiTestBase
{
    private const string ReportFolder = "TestResults";

    /// <inheritdoc/>
    protected override TimeSpan Timeout => TimeSpan.FromHours(2);

    [Test]
    [Explicit]
    public async Task Session_IsMeasured()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        Stopwatch seeding = Stopwatch.StartNew();
        await HeavyUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        seeding.Stop();
        await DatabaseStatements.EnableAsync(DbContextFactory, CancellationToken);
        string folder = Path.Combine(RepositoryFolder.Root(), ReportFolder);
        Directory.CreateDirectory(folder);
        string stamp = $"{DateTime.Now:yyyyMMdd-HHmmss}";

        await using PerformanceImage? image = PerformanceSettings.Image is { } imageName
            ? await PerformanceImage.StartAsync(imageName, App, CancellationToken)
            : null;

        IPage page = await OpenAsync(ScreenSize.Desktop, user, address: image?.Address);
        ICDPSession cdp = await page.Context.NewCDPSessionAsync(page);

        await cdp.SendAsync("Emulation.setCPUThrottlingRate",
            new Dictionary<string, object> { ["rate"] = PerformanceSettings.CpuSlowdown });

        Dictionary<string, List<SessionMeasurement>> measured = Steps.ToDictionary(static x => x.Name,
            static _ => new List<SessionMeasurement>());

        // Act
        for (int run = 0; run <= PerformanceSettings.SessionRuns; run++)
        {
            foreach (SessionStep step in Steps)
            {
                SessionMeasurement measurement = await MeasureAsync(page, step, run, image);

                // The first warms up
                if (run > 0)
                {
                    measured[step.Name].Add(measurement);
                }
            }
        }

        List<SessionStepResult> results = [];
        int profiledRun = PerformanceSettings.SessionRuns + 1;

        for (int index = 0; index < Steps.Count; index++)
        {
            SessionStep step = Steps[index];

            string file = Path.Combine(folder,
                $"session-{stamp}-{index + 1:00}-{step.Name.Replace(' ', '-').Replace(",", "")}.cpuprofile");

            await BrowserProfile.StartAsync(cdp);
            await step.RunAsync(page, profiledRun);
            PageProfile profile = await BrowserProfile.StopAsync(cdp, step.Name, file);
            results.Add(new SessionStepResult(step.Name, measured[step.Name], profile));
        }

        // Assert, only that every step was measured, what it took is for the report
        await File.WriteAllTextAsync(Path.Combine(folder, $"session-{stamp}.md"),
            SessionReport.Write(results, seeding.Elapsed, PerformanceSettings.CpuSlowdown, PerformanceSettings.Image),
            CancellationToken);

        await Assert.That(results).Count().IsEqualTo(Steps.Count);
    }

    /// <summary>
    /// What the user does, in order. Opening the app loads it in full, the rest is clicking through it as they would.
    /// </summary>
    private static readonly List<SessionStep> Steps =
    [
        new("Dashboard, opening the app", OpenAppAsync),
        new("Transactions, last 30 days", (page, _) => NavigateAsync(page, "Transactions", "/Transactions")),
        new("Transactions, any time", AnyTimeAsync),
        new("Transactions, scrolling on", ScrollOnAsync),
        new("Transactions, searching all time", SearchAsync),
        new("Tagging a transaction", TagAsync),
        new("Reports", (page, _) => NavigateAsync(page, "Reports", "/Reports")),
        new("Budgets", (page, _) => NavigateAsync(page, "Budgets", "/Budgets")),
        new("Accounts", (page, _) => NavigateAsync(page, "Accounts", "/Accounts")),
        new("Net worth", (page, _) => NavigateAsync(page, "Net worth", "/NetWorth")),
        new("Dashboard, going back", (page, _) => NavigateAsync(page, "Dashboard", "/"))
    ];

    /// <summary>
    /// Runs a step, counting the app's CPU, memory and database statements around it.
    /// </summary>
    private async Task<SessionMeasurement> MeasureAsync(IPage page, SessionStep step, int run,
        PerformanceImage? image)
    {
        await DatabaseStatements.ResetAsync(DbContextFactory, CancellationToken);
        ServerUsage? before = image is null ? null : await image.UsageAsync(CancellationToken);
        Stopwatch watch = Stopwatch.StartNew();
        await step.RunAsync(page, run);
        watch.Stop();
        ServerUsage? after = image is null ? null : await image.UsageAsync(CancellationToken);
        DatabaseUsage database = await DatabaseStatements.ReadAsync(DbContextFactory, CancellationToken);

        return new SessionMeasurement(watch.Elapsed, after?.Cpu - before?.Cpu, after?.MemoryBytes, database);
    }

    private static async Task OpenAppAsync(IPage page, int run)
    {
        await page.GotoAsync("/");
        await WaitUntilInteractiveAsync(page);
        await WaitUntilLoadedAsync(page);
    }

    /// <summary>
    /// Clicks the menu's <paramref name="link"/> and waits until the page it opens has loaded.
    /// </summary>
    private static async Task NavigateAsync(IPage page, string link, string path)
    {
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = link, Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == path);
        await SettledAsync(page);
    }

    /// <summary>
    /// Every transaction, from the date field's Any time.
    /// </summary>
    private static async Task AnyTimeAsync(IPage page, int run)
    {
        await Button(page, "Choose dates").ClickAsync();

        await page.GetByRole(AriaRole.Button,
            new PageGetByRoleOptions { Name = "Any time", Exact = true }).ClickAsync();

        await Button(page, "Apply").ClickAsync();
        await SettledAsync(page);
    }

    /// <summary>
    /// Scrolls the grid to its end, which loads the last page of the whole history.
    /// </summary>
    private static async Task ScrollOnAsync(IPage page, int run)
    {
        ILocator grid = page.Locator(".ft-transactions-grid .mud-table-container");

        await page.RunAndWaitForResponseAsync(() => grid.EvaluateAsync("x => x.scrollTo(0, x.scrollHeight)"),
            static x => x.Url.EndsWith("/api/transactions/page", StringComparison.Ordinal));

        await SettledAsync(page);
    }

    /// <summary>
    /// One shop's transactions over the whole history.
    /// </summary>
    private static async Task SearchAsync(IPage page, int run)
    {
        await page.GetByPlaceholder("Search descriptions and notes").FillAsync(HeavyUser.TaggedShop);
        await Button(page, "Apply").ClickAsync();
        await SettledAsync(page);
    }

    /// <summary>
    /// Adds a tag to one of the shop's transactions, a different one each run.
    /// </summary>
    private static async Task TagAsync(IPage page, int run)
    {
        await page.Locator($"button[aria-label^='Actions for {HeavyUser.TaggedShop}']").Nth(run).ClickAsync();

        await page.GetByRole(AriaRole.Menuitem, new PageGetByRoleOptions { Name = "Add tags", Exact = true })
            .ClickAsync();

        await Dialog(page).GetByLabel(HeavyUser.UntaggedTag).CheckAsync();
        await Button(page, "OK").ClickAsync();
        await Assertions.Expect(Dialog(page)).ToBeHiddenAsync();
        await SettledAsync(page);
    }

    /// <summary>
    /// Until the page has drawn what the click started, then until nothing on it is loading.
    /// </summary>
    private static async Task SettledAsync(IPage page)
    {
        await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
        await WaitUntilLoadedAsync(page);
    }
}
