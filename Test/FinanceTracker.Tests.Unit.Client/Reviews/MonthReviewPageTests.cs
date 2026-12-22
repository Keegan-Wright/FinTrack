using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using MonthReviewPage = FinanceTracker.Client.Pages.Insights.MonthReview;

namespace FinanceTracker.Tests.Unit.Client.Reviews;

public class MonthReviewPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc);

    private readonly IReviewService _reviewService = Substitute.For<IReviewService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly ApplicationState _applicationState = new();

    public MonthReviewPageTests()
    {
        AddBunitPersistentComponentState();
        IPayPeriodsService payPeriods = Substitute.For<IPayPeriodsService>();
        payPeriods.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.NoneYet(2026, 11));
        Services.AddSingleton(payPeriods);
        Services.AddSingleton(_reviewService);
        Services.AddSingleton(_exportsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        _reviewService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(October());

        _reviewService.GetMonthAsync(2026, 9, Arg.Any<CancellationToken>()).Returns(new MonthlyReview
        {
            Month = new DateOnly(2026, 9, 1), Start = new DateOnly(2026, 9, 1), End = new DateOnly(2026, 9, 30)
        });
    }

    [Test]
    public async Task Render_NoMonthAsked_OpensOnTheMonthJustEnded()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<MonthReviewPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("October 2026");
            await Assert.That(cut.Markup).Contains("£1,950.00 last month · £2,010.00 on average");
            await Assert.That(cut.Markup).Contains("Eating out £180.00, 38% above your 6 month average");
            await Assert.That(cut.Markup).Contains("£20.00 left");
            await Assert.That(cut.Markup).Contains(" – 9 Oct · £1,545.00 of £1,500.00 spent");
            await Assert.That(cut.Markup).Contains("£45.00 over");
            await Assert.That(cut.Markup).Contains("£150.00 in · £1,275.50 of £2,500.00 saved");
            await Assert.That(cut.Markup).Contains("£250.00 paid off · £7,750.00 left");
            await Assert.That(cut.Markup).Contains("Went up from £10.99 to £12.99 on 8 Oct");
            await Assert.That(cut.Markup).Contains("Sample Garage");
            await Assert.That(cut.Markup).Contains("4 transactions this month have no tag");
            await Assert.That(cut.Markup).Contains("1 of 1 lines followed");
        }
    }

    [Test]
    public async Task Render_NothingStoodOut_SaysSpendingWasUsual()
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo("/MonthlyReview?month=2026-09");

        // Act
        IRenderedComponent<MonthReviewPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Nothing stood out");
            await Assert.That(cut.Markup).DoesNotContain("have no tag");
            await Assert.That(cut.Markup).DoesNotContain("Payday allocation");
            await Assert.That(cut.Markup).DoesNotContain("Trips and projects");
        }
    }

    [Test]
    public async Task PreviousMonth_Clicked_ShowsIt()
    {
        // Arrange
        IRenderedComponent<MonthReviewPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("[aria-label='Previous month']").Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Nothing stood out"));
        await _reviewService.Received(1).GetMonthAsync(2026, 9, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DownloadPdf_Clicked_SavesTheMonthsReview()
    {
        // Arrange
        IRenderedComponent<MonthReviewPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("Download PDF")).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        await _exportsService.Received(1).WriteReviewAsync(2026, 10, Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<MonthReviewPage> RenderPage() =>
        Render<MonthReviewPage>(p => p.AddCascadingValue(_applicationState));

    private static MonthlyReview October() => new()
    {
        Month = new DateOnly(2026, 10, 1),
        Start = new DateOnly(2026, 10, 1),
        End = new DateOnly(2026, 10, 31),
        HasNext = true,
        MoneyIn = 2400m,
        MoneyOut = 2100m,
        PreviousIn = 2400m,
        PreviousOut = 1950m,
        AverageIn = 2400m,
        AverageOut = 2010m,
        WorthALook =
            [new ReviewHighlight { Category = "Eating out", ThisPeriod = 180m, Average = 130m, ChangePercent = 38 }],
        Budgets =
            [new ReviewBudget { BudgetId = Guid.NewGuid(), Name = "Groceries", Available = 300m, Spent = 280m,
                Left = 20m }],
        BudgetsLeft = 20m,
        OneOffBudgets =
        [
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Trip to Spain", StartsOn = new DateOnly(2026, 9, 26),
                EndsOn = new DateOnly(2026, 10, 9), Total = 1500m, Spent = 1545m, Left = -45m
            }
        ],
        Goals =
        [
            new ReviewGoal
            {
                SavingsGoalId = Guid.NewGuid(), Name = "Holiday", PutIn = 150m, Saved = 1275.5m, Target = 2500m
            }
        ],
        Debts = [new ReviewDebt { DebtId = Guid.NewGuid(), Name = "Car loan", Paid = 250m, Owed = 7750m }],
        Bills =
        [
            new ReviewBillChange
            {
                BillId = Guid.NewGuid(), Name = "Streaming", Kind = ReviewBillChangeKind.PriceChanged,
                On = new DateOnly(2026, 10, 8), From = 10.99m, Amount = 12.99m
            }
        ],
        Biggest =
        [
            new ReviewTransaction
            {
                TransactionId = Guid.NewGuid(), Description = "Sample Garage", Amount = 320m,
                On = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Utc), AccountName = "Current account"
            }
        ],
        Untagged = 4,
        Payday =
        [
            new ReviewPaydayLine
            {
                Kind = AllocationLineKind.SavingsGoal, Name = "Holiday", Given = 150m,
                Progress = AllocationLineProgress.Seen
            }
        ]
    };
}
