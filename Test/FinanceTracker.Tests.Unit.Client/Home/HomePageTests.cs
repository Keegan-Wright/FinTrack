using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Unit.Client.PaydayAllocations;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using HomePage = FinanceTracker.Client.Pages.Home;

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
    private readonly IDashboardLayoutService _layoutService = Substitute.For<IDashboardLayoutService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly ApplicationState _applicationState = new();

    public HomePageTests()
    {
        AddBunitPersistentComponentState();
        AddAuthorization().SetAuthorized("someone");

        IAccountService accountService = Substitute.For<IAccountService>();

        accountService.GetAccountsAndMostRecentTransactionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountAndTransactions>());

        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Transaction>());

        ISavingsGoalsService goalsService = Substitute.For<ISavingsGoalsService>();

        goalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview());

        IHouseholdMemberService householdService = Substitute.For<IHouseholdMemberService>();
        householdService.GetHouseholdIncomeAsync(Arg.Any<CancellationToken>()).Returns(new HouseholdIncome());

        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthHistory());

        _dashboardService.GetSpentInTimePeriod(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SpentInTimePeriod());

        _dashboardService.GetUpcomingPaymentsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<UpcomingPayment>());

        Services.AddSingleton(_dashboardService);
        Services.AddSingleton(accountService);
        Services.AddSingleton(_transactionsService);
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
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>()).Returns(new DashboardCards());

        _layoutService.SaveLayoutAsync(Arg.Any<DashboardCards>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<DashboardCards>());

        Services.AddSingleton(_layoutService);
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.NoneYet(2026, 11));
        Services.AddSingleton(householdService);
        Services.AddSingleton(_netWorthService);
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
            new SavedView { Id = viewId, Name = "Joint bills", Link = "#period=last-3-months&tag=Bills",
                IsPinned = true },
            new SavedView { Id = Guid.NewGuid(), Name = "Not pinned", Link = "#tag=Food" }
        ]);

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                new[] { new SpentInTimePeriodReport { TotalIn = 0m, TotalOut = -850m, TotalTransactions = 6 } }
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
            .Returns(YourPaydayAllocationsTests.SetUp());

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
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();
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
            .Returns(YourPaydayAllocationsTests.Suggested());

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

    [Test]
    public async Task Render_NoLayoutSaved_DrawsTheCardsInTheirUsualOrder()
    {
        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(SectionTitles(cut)).IsEquivalentTo(
            ["Safe to spend", "Cash flow", "Top spending", "Net worth", "Accounts", "Upcoming payments", "Budgets",
                "Savings goals"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_LayoutSaved_DrawsItsOrder_WithoutThoseHidden()
    {
        // Arrange
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>()).Returns(new DashboardCards
        {
            Order = [DashboardCard.Budgets, DashboardCard.Accounts, DashboardCard.NetWorth],
            Hidden = [DashboardCard.NetWorth, DashboardCard.CashFlow]
        });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert, those placed first, the rest after in their usual order
        await Assert.That(SectionTitles(cut)).IsEquivalentTo(
            ["Budgets", "Accounts", "Safe to spend", "Top spending", "Upcoming payments", "Savings goals"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_EverythingHidden_SaysHowToGetCardsBack()
    {
        // Arrange
        List<DashboardCard> every = Enum.GetValues<DashboardCard>().ToList();

        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>())
            .Returns(new DashboardCards { Order = every, Hidden = every });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(SectionTitles(cut)).IsEquivalentTo(["Nothing to show"]);
            await Assert.That(cut.Markup).Contains("Choose Edit dashboard to switch some back on");
        }
    }

    [Test]
    public async Task Edit_CardSwitchedOff_SavesTheLayout_AndHidesIt()
    {
        // Arrange
        IRenderedComponent<MudBlazor.MudDialogProvider> dialogs = Render<MudBlazor.MudDialogProvider>();
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task editing = StartEditing(cut);
        dialogs.WaitForElement("input[aria-label='Show Net worth']").Change(false);
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _layoutService.Received(1).SaveLayoutAsync(
            Arg.Is<DashboardCards>(static x => x.Hidden.SequenceEqual(new[] { DashboardCard.NetWorth })),
            Arg.Any<CancellationToken>()));

        cut.WaitForState(() => !SectionTitles(cut).Contains("Net worth"));
        await Assert.That(SectionTitles(cut)).DoesNotContain("Net worth");
    }

    [Test]
    public async Task Edit_ResetToUsual_ForgetsTheLayout()
    {
        // Arrange
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>())
            .Returns(new DashboardCards { Order = [DashboardCard.Budgets], Hidden = [DashboardCard.Budgets] });

        IRenderedComponent<MudBlazor.MudDialogProvider> dialogs = Render<MudBlazor.MudDialogProvider>();
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task editing = StartEditing(cut);
        dialogs.WaitForElement("button.mr-auto").Click();
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _layoutService.Received(1).ResetLayoutAsync(Arg.Any<CancellationToken>()));
        await _layoutService.DidNotReceive().SaveLayoutAsync(Arg.Any<DashboardCards>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Edit_ViewPinned_PinsIt_AndShowsIt()
    {
        // Arrange
        Guid viewId = Guid.NewGuid();

        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>())
            .Returns([new SavedView { Id = viewId, Name = "Joint bills", Link = "#tag=Bills" }]);

        IRenderedComponent<MudBlazor.MudDialogProvider> dialogs = Render<MudBlazor.MudDialogProvider>();
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task editing = StartEditing(cut);
        dialogs.WaitForElement("input[aria-label='Pin Joint bills']").Change(true);
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() =>
            _savedViewsService.Received(1).PinSavedViewAsync(viewId, true, Arg.Any<CancellationToken>()));
    }

    [Test]
    public async Task Render_ChartsHidden_DoesntLoadTheTransactions_SummaryCountsFromTheTotals()
    {
        // Arrange
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>()).Returns(new DashboardCards
        {
            Order = [DashboardCard.Summary, DashboardCard.CashFlow, DashboardCard.TopSpending],
            Hidden = [DashboardCard.CashFlow, DashboardCard.TopSpending]
        });

        _dashboardService.GetSpentInTimePeriod(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SpentInTimePeriod { TotalIn = 100m, TotalTransactions = 7 });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("7 transactions in range"));

        _transactionsService.DidNotReceive()
            .GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>());

        await Assert.That(cut.Markup).Contains("7 transactions in range");
    }

    [Test]
    public async Task Render_NetWorthHidden_DoesntLoadIt()
    {
        // Arrange
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>()).Returns(new DashboardCards
        {
            Order = [DashboardCard.NetWorth], Hidden = [DashboardCard.NetWorth]
        });

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Assert
        cut.WaitForState(() => SectionTitles(cut).Contains("Budgets"));
        await _netWorthService.DidNotReceive().GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RangeChanged_ReloadsOnlyWhatFollowsTheRange()
    {
        // Arrange
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));
        cut.WaitForState(() => SectionTitles(cut).Contains("Budgets"));
        _forecastService.ClearReceivedCalls();
        _budgetsService.ClearReceivedCalls();
        _netWorthService.ClearReceivedCalls();

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "This year").ClickAsync(new());

        // Assert, net worth from the start of the year, what doesn't follow the range left as it was
        cut.WaitForAssertion(() =>
            _netWorthService.Received(1).GetNetWorthAsync(new DateOnly(2026, 1, 1), Arg.Any<CancellationToken>()));

        await _forecastService.DidNotReceive().GetForecastAsync(Arg.Any<CancellationToken>());

        await _budgetsService.DidNotReceive()
            .GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_OnePartStillLoading_SpinsOnlyItsCard()
    {
        // Arrange, the forecast slow to come back
        TaskCompletionSource<CashFlowForecast> forecast = new();
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(forecast.Task);

        // Act
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));
        cut.WaitForState(() => cut.FindAll(".ft-loading-frame__overlay").Count == 1);
        string spinning = cut.Find(".ft-loading-frame:has(.ft-loading-frame__overlay)").TextContent;
        await cut.InvokeAsync(() => forecast.SetResult(new CashFlowForecast()));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(spinning).Contains("Safe to spend");
            cut.WaitForState(() => cut.FindAll(".ft-loading-frame__overlay").Count == 0);
            await Assert.That(cut.FindAll(".ft-loading-frame__overlay")).IsEmpty();
        }
    }

    [Test]
    public async Task Edit_HiddenCardSwitchedOn_LoadsOnlyWhatItNeeds()
    {
        // Arrange
        _layoutService.GetLayoutAsync(Arg.Any<CancellationToken>()).Returns(new DashboardCards
        {
            Order = [DashboardCard.NetWorth], Hidden = [DashboardCard.NetWorth]
        });

        IRenderedComponent<MudBlazor.MudDialogProvider> dialogs = Render<MudBlazor.MudDialogProvider>();
        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));
        cut.WaitForState(() => SectionTitles(cut).Contains("Budgets"));
        _budgetsService.ClearReceivedCalls();

        // Act
        Task editing = StartEditing(cut);
        dialogs.WaitForElement("input[aria-label='Show Net worth']").Change(true);
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() =>
            _netWorthService.Received(1).GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()));

        cut.WaitForState(() => SectionTitles(cut).Contains("Net worth"));

        await _budgetsService.DidNotReceive()
            .GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RangeChanged_WhileTheLastStillLoads_KeepsTheNewRangesFigures()
    {
        // Arrange, this month's totals slow, this year's quick
        TaskCompletionSource<SpentInTimePeriod> thisMonth = new();

        _dashboardService.GetSpentInTimePeriod(new DateTime(2026, 11, 1), Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>()).Returns(thisMonth.Task);

        _dashboardService.GetSpentInTimePeriod(new DateTime(2026, 1, 1), Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>()).Returns(new SpentInTimePeriod { TotalIn = 900m, TotalTransactions = 9 });

        IRenderedComponent<HomePage> cut = Render<HomePage>(p => p.AddCascadingValue(_applicationState));

        // Act, this year chosen, then this month's totals arrive late
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "This year").ClickAsync(new());
        cut.WaitForState(() => cut.Markup.Contains("9 transactions in range"));
        await cut.InvokeAsync(() => thisMonth.SetResult(new SpentInTimePeriod { TotalIn = 1m, TotalTransactions = 1 }));

        // Assert
        await Assert.That(cut.Markup).Contains("9 transactions in range");
    }

    /// <summary>
    /// Presses Edit dashboard, without waiting for the editor to close.
    /// </summary>
    private static Task StartEditing(IRenderedComponent<HomePage> cut) =>
        cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Edit dashboard").ClickAsync(new());

    /// <summary>
    /// Each card's title, first to last, as drawn.
    /// </summary>
    private static List<string> SectionTitles(IRenderedComponent<HomePage> cut) =>
        cut.FindAll(".ft-section__heading > .mud-typography-subtitle1")
            .Select(static x => x.TextContent.Trim())
            .ToList();
}
