#if FINTRACK_AI
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Ai;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Integration.Ai;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Takes the AI docs' screenshots, as <see cref="ScreenshotTests"/> does the rest. Needs the AI build.
/// <code>
/// dotnet test --project Test/FinanceTracker.Tests.Integration -- --treenode-filter '/*/*/AiScreenshotTests/*'
/// </code>
/// </summary>
[Explicit]
[NotInParallel(nameof(AiModelTests))]
[ParallelLimiter<UiParallelLimit>]
public class AiScreenshotTests : UiTestBase
{
    private const string ImagesFolder = "Docs/images";
    private const string Question = "How much did I spend on groceries last month?";
    private const string Tag = "Groceries";

    public static IEnumerable<ScreenSize> DesktopAndPhone()
    {
        yield return ScreenSize.Desktop;
        yield return ScreenSize.Phone;
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Chat_IsCaptured(ScreenSize screen)
    {
        // Arrange, the stand in answers with what the data really has, so the amount is ticked
        await AllowModelsAsync();
        string username = $"{ScreenshotUser.FirstName}.ai.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        await new AiApiClient(Http(user)).ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);
        DateOnly thisMonth = DateOnly.FromDateTime(NowFor(user).AddDays(1 - NowFor(user).Day));
        DateOnly from = thisMonth.AddMonths(-1);
        DateOnly to = thisMonth.AddDays(-1);
        decimal spent = await SpentAsync(user, from, to);
        App.Ollama.AnswerWithTool(Question, "get_totals", new
        {
            from, to, tags = new[] { Tag }
        }, $"You spent **£{spent:N2}** on {Tag} between {from:d MMMM} and {to:d MMMM yyyy}.");
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/Ai");

        // Act
        await page.GetByLabel("Your question").FillAsync(Question);
        await Button(page, "Ask").ClickAsync();
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("Took ");

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync($"£{spent:N2}");
        await CaptureAsync(page, "ai-chat", screen);
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Settings_IsCaptured(ScreenSize screen)
    {
        // Arrange
        await AllowModelsAsync();
        IPage page = await OpenAsync(screen, App.FirstUser, false);

        // Act
        await GoToAsync(page, "/Ai/Settings");
        await Assertions.Expect(page.GetByText(FakeOllama.BigModel).First).ToBeVisibleAsync();

        // Assert
        await CaptureAsync(page, "ai-settings", screen);
    }

    private async Task AllowModelsAsync() =>
        await new AiModelSettingsApiClient(Http(App.FirstUser)).SaveSettingsAsync(
            new SaveAiModelSettings { Allowed = [FakeOllama.SmallModel], Default = FakeOllama.SmallModel },
            CancellationToken);

    /// <summary>
    /// What the user spent on the tag, as the reports have it.
    /// </summary>
    private async Task<decimal> SpentAsync(SignedInUser user, DateOnly from, DateOnly to)
    {
        FilterTransactions filter = new()
        {
            FromDate = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            ToDate = to.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc),
            Tags = [Tag]
        };
        decimal spent = 0;
        await foreach (SpentInTimePeriodReport report in ApiFor(user).Get<IReportService>()
                           .GetSpentInTimePeriodReportAsync(filter, CancellationToken))
        {
            spent -= report.TotalOut;
        }

        return spent;
    }

    private static async Task CaptureAsync(IPage page, string name, ScreenSize screen)
    {
        await page.EvaluateAsync("() => document.querySelectorAll('.mud-snackbar').forEach(x => x.remove())");
        await page.WaitForTimeoutAsync(1000);
        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"{name}-{screen.Name.ToLowerInvariant()}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });
        await Assert.That(File.Exists(file)).IsTrue();
    }

    private IHttpClientFactory Http(SignedInUser user) => ApiFor(user).Get<IHttpClientFactory>();
}
#endif
