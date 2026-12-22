using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using YearReviewPage = FinanceTracker.Client.Pages.Insights.YearReview;

namespace FinanceTracker.Tests.Unit.Client.Reviews;

public class YearReviewPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CarId = Guid.NewGuid();

    private readonly IReviewService _reviewService = Substitute.For<IReviewService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly ApplicationState _applicationState = new();

    public YearReviewPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_reviewService);
        Services.AddSingleton(_exportsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        _reviewService.GetYearAsync(Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Year(call.ArgAt<int>(0), call.ArgAt<bool>(1)));
    }

    [Test]
    public async Task Render_NoYearAsked_ShowsTheCalendarYearSoFar()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<YearReviewPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await _reviewService.Received(1).GetYearAsync(2026, false, Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("isn't over yet");
            await Assert.That(cut.Markup).Contains("Most went out in March");
            await Assert.That(cut.Markup).Contains("Groceries");
            await Assert.That(cut.Markup).Contains("Holiday reached");
            await Assert.That(cut.Markup).Contains("Credit card paid off");
            await Assert.That(cut.Markup).Contains("Trip to Spain");
            await Assert.That(cut.Markup).Contains("£45.00 over");
        }
    }

    [Test]
    public async Task TaxYear_Chosen_ShowsTheTaxYearTodayIsIn()
    {
        // Arrange
        IRenderedComponent<YearReviewPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("Tax year")).Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("2026 to 2027 tax year"));
        await _reviewService.Received(1).GetYearAsync(2026, true, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Link_WithAYearAndTaxYear_OpensOnIt()
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo("/YearInReview?year=2025&taxYear=true");

        // Act
        IRenderedComponent<YearReviewPage> cut = RenderPage();

        // Assert
        await _reviewService.Received(1).GetYearAsync(2025, true, Arg.Any<CancellationToken>());
        await Assert.That(cut.Markup).Contains("2025 to 2026 tax year");
    }

    [Test]
    public async Task DownloadPdf_TaxYearClicked_SavesThatYearsReview()
    {
        // Arrange
        IRenderedComponent<YearReviewPage> cut = RenderPage();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("Tax year")).Click());
        cut.WaitForState(() => cut.Markup.Contains("tax year"));

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("Download PDF")).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        await _exportsService.Received(1).WriteYearReviewAsync(2026, true, Arg.Any<Stream>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_AssetCosts_ListsEachWithALinkToIt()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<YearReviewPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Running costs");
            await Assert.That(cut.FindAll($"a[href='Assets/{CarId}']")).Count().IsEqualTo(1);
            await Assert.That(cut.Markup).Contains("£1,240.00");
        }
    }

    private IRenderedComponent<YearReviewPage> RenderPage() =>
        Render<YearReviewPage>(p => p.AddCascadingValue(_applicationState));

    private static YearInReview Year(int year, bool taxYear)
    {
        DateOnly start = taxYear ? new DateOnly(year, 4, 6) : new DateOnly(year, 1, 1);

        return new YearInReview
        {
            Start = start,
            End = start.AddYears(1).AddDays(-1),
            IsTaxYear = taxYear,
            IsCurrent = year == 2026,
            MoneyIn = 4800m,
            MoneyOut = 4400m,
            Months =
            [
                new ReviewMonthTotal { Month = new DateOnly(year, 3, 1), MoneyIn = 2400m, MoneyOut = 2900m },
                new ReviewMonthTotal { Month = new DateOnly(year, 4, 1), MoneyIn = 2400m, MoneyOut = 1500m }
            ],
            BiggestCategories = [new ReviewCategory { Category = "Groceries", Spent = 600m }],
            BiggestMonth = new DateOnly(year, 3, 1),
            GoalsReached = ["Holiday"],
            AssetCosts = [new ReviewAssetCost { AssetId = CarId, Name = "Car", Total = 1_240m }],
            OneOffBudgets =
        [
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Trip to Spain", StartsOn = new DateOnly(2026, 9, 26),
                EndsOn = new DateOnly(2026, 10, 9), Total = 1500m, Spent = 1545m, Left = -45m
            }
        ],
        DebtsCleared = ["Credit card"]
        };
    }
}
