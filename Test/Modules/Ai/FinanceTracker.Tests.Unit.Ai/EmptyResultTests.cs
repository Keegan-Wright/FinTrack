using System.Text.Json;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.UnusualActivity;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// A model mustn't take finding nothing as an answer, so each tool says when it did.
/// </summary>
public class EmptyResultTests : AiToolTestBase
{
    public EmptyResultTests()
    {
        ITransactionsService transactions = Substitute.For<ITransactionsService>();

        transactions.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<Transaction>());

        IReportService reports = Substitute.For<IReportService>();

        reports.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInTimePeriodReport>());

        reports.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInCategoryReport>());

        reports.GetAccountBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInAccountReport>());

        reports.GetPlacesAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>()).Returns(new PlacesReport());

        reports.GetInflationAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new InflationReport { From = new DateOnly(2026, 4, 1), To = new DateOnly(2026, 4, 30) });

        reports.GetSpendingCalendarAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new SpendingCalendar());

        IBillsService bills = Substitute.For<IBillsService>();

        bills.GetMonthAsync(2026, 5, Arg.Any<CancellationToken>())
            .Returns(new BillMonthOverview { Month = new DateOnly(2026, 5, 1) });

        IDashboardService dashboard = Substitute.For<IDashboardService>();

        dashboard.GetUpcomingPaymentsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<UpcomingPayment>());

        IBudgetsService budgets = Substitute.For<IBudgetsService>();

        budgets.GetMonthAsync(2026, 5, Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview { Month = new DateOnly(2026, 5, 1) });

        budgets.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns([]);
        budgets.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Budget>());
        IDebtsService debts = Substitute.For<IDebtsService>();
        debts.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Debt>());
        ISavingsGoalsService goals = Substitute.For<ISavingsGoalsService>();
        goals.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<SavingsGoal>());
        INetWorthService netWorth = Substitute.For<INetWorthService>();
        netWorth.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(new NetWorthHistory());
        IAssetsService assets = Substitute.For<IAssetsService>();
        assets.GetAssetsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Asset>());

        IRenewalsService renewals = Substitute.For<IRenewalsService>();
        renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);

        Services.AddSingleton(transactions);
        Services.AddSingleton(reports);
        Services.AddSingleton(bills);
        Services.AddSingleton(dashboard);
        Services.AddSingleton(budgets);
        Services.AddSingleton(debts);
        Services.AddSingleton(assets);
        Services.AddSingleton(renewals);
        Services.AddSingleton(goals);
        Services.AddSingleton(netWorth);
        Services.AddSingleton(Substitute.For<IOpenBankingService>());
        Services.AddSingleton(Substitute.For<ICalendarService>());
        Services.AddSingleton(Substitute.For<IRulesService>());
        Services.AddSingleton(Substitute.For<IClassificationService>());
        IHealthService health = Substitute.For<IHealthService>();
        health.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(new HealthFigures());
        Services.AddSingleton(health);
        IMoneyOwedService moneyOwed = Substitute.For<IMoneyOwedService>();
        moneyOwed.GetOwedAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<OwedMoney>());
        Services.AddSingleton(moneyOwed);
        ISettleUpService settleUp = Substitute.For<ISettleUpService>();
        settleUp.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<SettleUpPerson>());
        Services.AddSingleton(settleUp);
        IUnusualActivityReader unusual = Substitute.For<IUnusualActivityReader>();

        unusual.GetUnusualAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new List<UnusualPayment>());

        Services.AddSingleton(unusual);
    }

    [Test]
    [Arguments("get_totals", "{}", "No transactions matched")]
    [Arguments("get_spending_breakdown", """{"by":"Tag"}""", "No transactions matched")]
    [Arguments("get_spending_breakdown", """{"by":"Account"}""", "No transactions matched")]
    [Arguments("search_transactions", "{}", "No transactions matched")]
    [Arguments("get_bills", """{"year":2026,"month":5}""", "No bills")]
    [Arguments("get_upcoming_payments", "{}", "No bills")]
    [Arguments("get_budgets", """{"year":2026,"month":5}""", "No monthly budgets")]
    [Arguments("get_one_off_budgets", "{}", "no one-off budgets in FinTrack")]
    [Arguments("get_debts", "{}", "no debts in FinTrack")]
    [Arguments("get_savings_goals", "{}", "no savings goals in FinTrack")]
    [Arguments("get_net_worth", "{}", "isn't known")]
    [Arguments("list_accounts", "{}", "no accounts in FinTrack")]
    [Arguments("list_banks", "{}", "no banks in FinTrack")]
    [Arguments("list_bills", "{}", "no bills in FinTrack")]
    [Arguments("get_regular_payments", "{}", "no standing orders or direct debits")]
    [Arguments("get_balance_history", "{}", "no balances")]
    [Arguments("get_days", """{"from":"2026-05-01"}""", "nothing on those days")]
    [Arguments("get_events", "{}", "no events in FinTrack")]
    [Arguments("get_rules", "{}", "no rules in FinTrack")]
    [Arguments("get_places", "{}", "No transactions matched")]
    [Arguments("get_inflation", "{}", "nothing to compare")]
    [Arguments("get_daily_spending", "{}", "Nothing was spent")]
    [Arguments("get_health", "{}", "no finished months")]
    [Arguments("get_money_owed", "{}", "no money expected back")]
    [Arguments("get_unusual_activity", "{}", "Nothing worth a second look")]
    [Arguments("get_settle_up", "{}", "no one to settle up with")]
    [Arguments("get_asset_costs", "{}", "no assets in FinTrack")]
    [Arguments("get_renewals", "{}", "no renewals in FinTrack")]
    public async Task NothingFound_IsSaid(string tool, string arguments, string expected)
    {
        // Act
        JsonElement result = await CallAsync(tool, JsonSerializer.Deserialize<JsonElement>(arguments));

        // Assert
        await Assert.That(result.GetProperty("note").GetString()).Contains(expected);
    }

    [Test]
    public async Task ComparingPeriods_NothingFoundInEither_IsSaidForBoth()
    {
        // Act
        JsonElement result = await CallAsync("compare_periods", new
        {
            firstFrom = "2026-04-01", firstTo = "2026-04-30", secondFrom = "2026-05-01", secondTo = "2026-05-31"
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("first").GetProperty("note").GetString()).Contains("No transactions");
            await Assert.That(result.GetProperty("second").GetProperty("note").GetString()).Contains("No transactions");

            await Assert.That(result.GetProperty("link").GetString())
                .IsEqualTo("/Reports#from=2026-04-01&to=2026-05-31");
        }
    }

    [Test]
    [Arguments("get_bills", "/Bills?month=2026-05")]
    [Arguments("get_budgets", "/Budgets?month=2026-05")]
    public async Task Link_OpensTheMonthAskedFor(string tool, string expected)
    {
        // Act
        JsonElement result = await CallAsync(tool, new { year = 2026, month = 5 });

        // Assert
        await Assert.That(result.GetProperty("link").GetString()).IsEqualTo(expected);
    }
}
