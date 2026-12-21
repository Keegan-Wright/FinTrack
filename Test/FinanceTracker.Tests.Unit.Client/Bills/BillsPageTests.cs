using BillsPage = FinanceTracker.Client.Pages.Bills;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Bills;

public class BillsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);

    private readonly IBillsService _billsService = Substitute.For<IBillsService>();
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();
    private readonly IYearlyCostsService _yearlyCostsService = Substitute.For<IYearlyCostsService>();
    private readonly ApplicationState _applicationState = new();

    public BillsPageTests()
    {
        AddBunitPersistentComponentState();
        ITransactionsService transactionsService = Substitute.For<ITransactionsService>();
        transactionsService.GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionAccountFilter>());

        Services.AddSingleton(_billsService);
        IRenewalsService renewals = Substitute.For<IRenewalsService>();
        renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(renewals);
        Services.AddSingleton(_payPeriodsService);
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.NoneYet(2026, 10));
        Services.AddSingleton(transactionsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));

        ISavingsGoalsService goals = Substitute.For<ISavingsGoalsService>();
        goals.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<FinanceTracker.Contracts.SavingsGoals.SavingsGoal>());
        Services.AddSingleton(goals);
        Services.AddSingleton(Substitute.For<ICalendarService>());
        Services.AddSingleton(Substitute.For<IAssetsService>());
        Services.AddSingleton(_yearlyCostsService);
        _yearlyCostsService.GetYearlyCostsAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceTracker.Contracts.YearlyCosts.YearlyCosts());

        _billsService.GetBillsAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { BillTextTests.Bill() }.ToAsyncEnumerable());
        _billsService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(Overview(10));
        _billsService.GetMonthAsync(2026, 9, Arg.Any<CancellationToken>()).Returns(Overview(9));
    }

    [Test]
    public async Task Render_ThisMonth_ShowsTheTotalsAndEachBill()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("October 2026");
            await Assert.That(cut.Markup).Contains("Committed a month");
            await Assert.That(cut.Markup).Contains("£9.99 of £9.99 paid");
            await Assert.That(cut.Markup).Contains("Energy");
            await Assert.That(cut.Markup).Contains("Paid 12 Oct");
            await Assert.That(cut.FindAll("[aria-label='Actions for Energy']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Link_WithAMonth_OpensOnIt()
    {
        // Arrange
        using CultureScope culture = new();
        Services.GetRequiredService<NavigationManager>().NavigateTo("/Bills?month=2026-09");

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("September 2026");
    }

    [Test]
    public async Task PreviousMonth_ShowsItAsItEndedWithoutActions()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Act
        cut.Find("button[aria-label='Previous month']").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("September 2026");
            await Assert.That(cut.Markup).Contains("As it ended");
            await Assert.That(cut.FindAll("[aria-label='Actions for Energy']")).IsEmpty();
        }
    }

    [Test]
    public async Task SuggestionsWaiting_PointsToTheReviewPage()
    {
        // Arrange
        _billsService.GetSuggestionCountAsync(Arg.Any<CancellationToken>()).Returns(2);

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("2 repeat payments look like subscriptions");
            await Assert.That(cut.FindAll("a[href='Review/Subscriptions']")).Count().IsEqualTo(1);
            await Assert.That(_applicationState.SubscriptionsToReview).IsEqualTo(2);
        }
    }

    [Test]
    public async Task EndedBills_ListedOnTheirOwn()
    {
        // Arrange
        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            BillTextTests.Bill(), BillTextTests.Bill("Old gym", endedOn: new DateOnly(2026, 8, 1))
        }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Ended");
            await Assert.That(cut.Markup).Contains("Old gym");
        }
    }

    [Test]
    public async Task EndedThisMonth_ListedOnlyInTheMonthItWasDue()
    {
        // Arrange, ended after it was due in October, so October still lists it
        Bill ended = BillTextTests.Bill(endedOn: new DateOnly(2026, 10, 20));
        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(new[] { ended }.ToAsyncEnumerable());
        BillMonthOverview october = Overview(10);
        october.Bills[0] = new BillStatus { Bill = ended, Periods = october.Bills[0].Periods };
        _billsService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(october);

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert, once, where it can still be reopened
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("[aria-label='Actions for Energy']")).Count().IsEqualTo(1);
            await Assert.That(cut.Markup).DoesNotContain("Nothing more is due on these");
        }
    }

    [Test]
    public async Task NoBills_SaysWhereTheyComeFrom()
    {
        // Arrange
        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Bill>());
        _billsService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>())
            .Returns(new BillMonthOverview { Month = new DateOnly(2026, 10, 1), IsCurrent = true });

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Your standing orders and direct debits show here after a sync");
    }

    [Test]
    public async Task Synced_RefreshesTheMonthShownAndTheBills()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<BillsPage> cut = RenderPage();
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Previous month']").Click());
        cut.WaitForState(() => cut.Markup.Contains("September 2026"));
        _billsService.GetSuggestionCountAsync(Arg.Any<CancellationToken>()).Returns(2);

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("September 2026");
            await Assert.That(cut.Markup).Contains("2 repeat payments look like subscriptions");
            await _billsService.Received(2).GetMonthAsync(2026, 9, Arg.Any<CancellationToken>());
            await _billsService.Received(1).GetMonthAsync(2026, 10, Arg.Any<CancellationToken>());
            _billsService.Received(2).GetBillsAsync(Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_PayPickedUp_OpensOnThePayPeriodWithItsDates()
    {
        // Arrange
        using CultureScope culture = new();
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.FromPayToPay());
        _billsService.GetMonthAsync(2026, 11, Arg.Any<CancellationToken>()).Returns(new BillMonthOverview
        {
            Month = new DateOnly(2026, 11, 1),
            Start = new DateOnly(2026, 10, 30),
            End = new DateOnly(2026, 11, 29),
            IsCurrent = true
        });

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("November 2026");
            await Assert.That(cut.Markup).Contains("30 Oct – 29 Nov");
            await Assert.That(cut.Markup).DoesNotContain("As it ended");
        }
    }

    [Test]
    public async Task Render_YearlyCosts_SaysWhatToPutAsideForEach()
    {
        // Arrange
        using CultureScope culture = new();
        _yearlyCostsService.GetYearlyCostsAsync(Arg.Any<CancellationToken>()).Returns(
            new FinanceTracker.Contracts.YearlyCosts.YearlyCosts
            {
                SetAsidePerMonth = 213.33m,
                Costs =
                [
                    new FinanceTracker.Contracts.YearlyCosts.YearlyCost
                    {
                        Source = FinanceTracker.Contracts.YearlyCosts.YearlyCostSource.Bill,
                        SourceId = Guid.NewGuid(), Name = "Car insurance", Amount = 640m,
                        NextOn = new DateOnly(2027, 1, 21), TimesAYear = 1, SetAsidePerMonth = 213.33m,
                        CanChange = true
                    }
                ]
            });

        // Act
        IRenderedComponent<BillsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("£213.33 a month covers this by its date"), TestTimeouts.Wait);
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Car insurance");
            await Assert.That(cut.Markup).Contains("Due 21 Jan 2027 · Yearly");
            await Assert.That(cut.Markup).Contains("No savings goal");
            await Assert.That(cut.FindAll("[aria-label='Savings goal for Car insurance']")).Count().IsEqualTo(1);
        }
    }

    private IRenderedComponent<BillsPage> RenderPage() =>
        Render<BillsPage>(p => p.AddCascadingValue(_applicationState));

    private static BillMonthOverview Overview(int month) => new()
    {
        Month = new DateOnly(2026, month, 1),
        IsCurrent = month == 10,
        Committed = 9.99m,
        Due = 9.99m,
        Paid = 9.99m,
        Bills =
        [
            new BillStatus
            {
                Bill = BillTextTests.Bill(),
                Periods =
                [
                    new BillPeriod
                    {
                        Due = new DateOnly(2026, month, 12), Expected = 9.99m, Paid = 9.99m, State = BillState.Paid,
                        PaidOn = new DateOnly(2026, month, 12)
                    }
                ]
            }
        ]
    };
}
