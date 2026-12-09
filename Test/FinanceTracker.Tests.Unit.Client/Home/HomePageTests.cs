using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.SavedViews;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Unit.Client.PaydayAllocations;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using HomePage = FinanceTracker.Client.Pages.Home;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Home;

public class HomePageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly IDashboardService _dashboardService = Substitute.For<IDashboardService>();
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();

    private readonly IPaydayAllocationService _paydayAllocationService =
        Substitute.For<IPaydayAllocationService>();
    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();
    private readonly IHealthService _healthService = Substitute.For<IHealthService>();
    private readonly ISavedViewsService _savedViewsService = Substitute.For<ISavedViewsService>();
    private readonly IReportService _reportService = Substitute.For<IReportService>();
    private readonly ApplicationState _applicationState = new();

    public HomePageTests()
    {
        AddBunitPersistentComponentState();
        AddAuthorization().SetAuthorized("someone");

        IAccountService accountService = Substitute.For<IAccountService>();
        accountService.GetAccountsAndMostRecentTransactionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountAndTransactions>());
        ITransactionsService transactionsService = Substitute.For<ITransactionsService>();
        transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Transaction>());
        ISavingsGoalsService goalsService = Substitute.For<ISavingsGoalsService>();
        goalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());
        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview());
        IHouseholdMemberService householdService = Substitute.For<IHouseholdMemberService>();
        householdService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<HouseholdMember>());
        INetWorthService netWorthService = Substitute.For<INetWorthService>();
        netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthHistory());

        _dashboardService.GetSpentInTimePeriod(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SpentInTimePeriod());
        _dashboardService.GetUpcomingPaymentsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<UpcomingPayment>());

        Services.AddSingleton(_dashboardService);
        Services.AddSingleton(accountService);
        Services.AddSingleton(transactionsService);
        Services.AddSingleton(goalsService);
        Services.AddSingleton(_budgetsService);
        Services.AddSingleton(_payPeriodsService);
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation());
        Services.AddSingleton(_paydayAllocationService);
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast());
        Services.AddSingleton(_forecastService);
        _healthService.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(new HealthFigures());
        Services.AddSingleton(_healthService);
        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(_savedViewsService);
        Services.AddSingleton(_reportService);
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.NoneYet(2026, 11));
        Services.AddSingleton(householdService);
        Services.AddSingleton(netWorthService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_HealthFigures_ShowTheCard()
    {
        // Arrange
        _healthService.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(new HealthFigures
        {
            Months = [new HealthMonth
            {
                Year = 2026, MonthNumber = 11, Start = new DateOnly(2026, 11, 1), End = new DateOnly(2026, 11, 30),
                MoneyIn = 1000m, SavingsRate = 12
            }]
        });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(cut.Markup).Contains("Savings rate");
    }

    [Test]
    public async Task Render_PinnedView_ShowsWhatItMatches_AndLinksToIt()
    {
        // Arrange
        using CultureScope culture = new();
        Guid viewId = Guid.NewGuid();
        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new SavedView { Id = viewId, Name = "Joint bills", Link = "#period=last-3-months&tag=Bills", IsPinned = true },
            new SavedView { Id = Guid.NewGuid(), Name = "Not pinned", Link = "#tag=Food" }
        ]);
        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[] { new SpentInTimePeriodReport { TotalIn = 0m, TotalOut = -850m, TotalTransactions = 6 } }
                .ToAsyncEnumerable());

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert, over the view's own dates, the last 3 months to today
        cut.WaitForState(() => cut.Markup.Contains("Pinned views"));
        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".ft-pinned-views__view").GetAttribute("href"))
                .IsEqualTo($"Transactions?view={viewId}#period=last-3-months&tag=Bills");
            await Assert.That(cut.Markup).Contains("Last 3 months");
            await Assert.That(cut.Markup).Contains("-£850.00");
            await Assert.That(cut.Markup).Contains("6 transactions");
            await Assert.That(cut.Markup).DoesNotContain("Not pinned");
            _reportService.Received(1).GetSpentInTimePeriodReportAsync(
                Arg.Is<FilterTransactions>(x => x.Tags!.SequenceEqual(new[] { "Bills" })),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_NothingPinned_NoCard()
    {
        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("Pinned views");
    }

    [Test]
    public async Task Render_PayPickedUp_ThisPayPeriodFromPayDay()
    {
        // Arrange
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.FromPayToPay());

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "This pay period"))
                .IsTrue();
            await _dashboardService.Received(1).GetSpentInTimePeriod(new DateTime(2026, 10, 30), Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>());
            await _budgetsService.Received(1).GetMonthAsync(2026, 11, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_ForecastFound_ShowsWhatsSafeToSpendUntilPayday()
    {
        // Arrange
        using CultureScope culture = new();
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast
        {
            Accounts = [new ForecastAccount { AccountId = Guid.NewGuid(), Name = "Current" }],
            NextPayday = new DateOnly(2026, 11, 27),
            SpendUntil = new DateOnly(2026, 11, 26),
            SafeToSpendPerDay = 24m,
            LowestBalance = 5_212m,
            LowestOn = new DateOnly(2026, 11, 21),
            LowestSpendableBalance = 212m,
            LowestSpendableOn = new DateOnly(2026, 11, 21)
        });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Safe to spend");
            await Assert.That(cut.Markup).Contains("£24.00");
            await Assert.That(cut.Markup).Contains("Lowest £212.00 on Sat 21 Nov");
        }
    }

    [Test]
    public async Task Render_PaydayAllocationSetUp_ShowsWhatEachLineGets()
    {
        // Arrange
        using CultureScope culture = new();
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocations.SetUp());

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Payday 1 November · £2,400.00 to share out");
            await Assert.That(cut.Markup).Contains("Bills due before next payday");
            await Assert.That(cut.Markup).Contains("£1,600.00");
        }
    }

    [Test]
    public async Task Render_PaydayAllocationAllMoved_LeavesTheCardOff()
    {
        // Arrange
        YourPaydayAllocation allocation = YourPaydayAllocations.SetUp();
        AllocatedPayday payday = allocation.Payday!;
        YourPaydayAllocation done = new()
        {
            IsSetUp = true, AccountId = allocation.AccountId, AccountName = allocation.AccountName,
            Lines = allocation.Lines,
            Payday = new AllocatedPayday
            {
                PayDay = payday.PayDay, NextPayDay = payday.NextPayDay, Amount = payday.Amount,
                Lines = payday.Lines, IsDone = true
            }
        };
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(done);

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("to share out");
    }

    [Test]
    public async Task Render_OnlyASuggestedPaydayAllocation_LeavesTheCardOff()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocations.Suggested());

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("Bills due before next payday");
    }

    [Test]
    public async Task Synced_RefreshesTheChosenRange()
    {
        // Arrange
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "This year").ClickAsync(new());
        _dashboardService.ClearReceivedCalls();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert, this year's figures, not the month's it opened with
        await _dashboardService.Received(1).GetSpentInTimePeriod(new DateTime(2026, 1, 1), Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>());
    }
}
