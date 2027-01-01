using System.Globalization;
using System.Text.Json.Serialization;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// Everything the dashboard shows for one date range. Each part is loaded on its own, see <see cref="DashboardPart"/>,
/// and noted in <see cref="Loaded"/> once it's in. Persisted from the prerender as one value, with its range, so the
/// browser shows exactly what the server loaded.
/// </summary>
public sealed record DashboardData
{
    /// <summary>
    /// Nothing loaded yet.
    /// </summary>
    public static DashboardData Empty { get; } = new();

    /// <summary>
    /// The range chosen.
    /// </summary>
    public DashboardRangePreset Preset { get; init; } = DashboardRangePreset.ThisMonth;

    /// <summary>
    /// Whether this month is the pay period, from the last pay, rather than the calendar month.
    /// </summary>
    public bool FollowsPay { get; init; }

    /// <summary>
    /// The range's start, local (server) time.
    /// </summary>
    public DateTime FromDate { get; init; }

    /// <summary>
    /// The range's end, local (server) time.
    /// </summary>
    public DateTime ToDate { get; init; }

    /// <summary>
    /// Money in and out over the range, null until loaded.
    /// </summary>
    public SpentInTimePeriod? Spent { get; init; }

    /// <summary>
    /// Money in and out change against the previous range, null when it had none. See
    /// <see cref="DashboardRange.ComparedWith"/>.
    /// </summary>
    public decimal? TrendIn { get; init; }

    /// <inheritdoc cref="TrendIn"/>
    public decimal? TrendOut { get; init; }

    /// <summary>
    /// The parts loaded so far, for the current range.
    /// </summary>
    public List<DashboardPart> Loaded { get; init; } = [];

    /// <summary>
    /// The total of the user's account balances in the app's currency. Money isn't converted, so others are left out.
    /// </summary>
    [JsonIgnore]
    public decimal TotalBalance => Accounts
        .Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
        .Sum(static x => x.AccountBalance);

    /// <summary>
    /// What the household takes home a month, 0 when no one's income is known. Only the user's own in Just me.
    /// </summary>
    public decimal MonthlyHouseholdIncome { get; init; }

    /// <summary>
    /// Whether <see cref="MonthlyHouseholdIncome"/> is only the user's own, as they chose Just me.
    /// </summary>
    public bool IncomeIsJustYou { get; init; }

    /// <summary>
    /// The household's income over the range, null when it isn't known.
    /// </summary>
    [JsonIgnore]
    public HouseholdIncomeInRange? HouseholdIncome =>
        HouseholdIncomeInRange.For(MonthlyHouseholdIncome, IncomeIsJustYou, Preset, DateOnly.FromDateTime(ToDate));

    /// <summary>
    /// The range's transactions, for the charts, capped at <see cref="ChartNote"/>'s limit.
    /// </summary>
    public List<Transaction> Transactions { get; init; } = [];

    /// <summary>
    /// Set when <see cref="Transactions"/> was capped.
    /// </summary>
    public string? ChartNote { get; init; }

    /// <summary>
    /// The payments due soon.
    /// </summary>
    public List<UpcomingPayment> UpcomingPayments { get; init; } = [];

    /// <summary>
    /// The user's accounts, each with its latest transactions.
    /// </summary>
    public List<AccountAndTransactions> Accounts { get; init; } = [];

    /// <summary>
    /// The user's savings goals.
    /// </summary>
    public List<SavingsGoal> SavingsGoals { get; init; } = [];

    /// <summary>
    /// How this month's budgets are going, null until loaded.
    /// </summary>
    public BudgetMonthOverview? Budgets { get; init; }

    /// <summary>
    /// Net worth over the range, null until loaded.
    /// </summary>
    public NetWorthHistory? NetWorth { get; init; }

    /// <summary>
    /// The user's payday allocation, or the one suggested when they haven't set one up.
    /// </summary>
    public YourPaydayAllocation? PaydayAllocation { get; init; }

    /// <summary>
    /// What's safe to spend until payday, from the cash flow forecast, null until loaded.
    /// </summary>
    public SafeToSpend? SafeToSpend { get; init; }

    /// <summary>
    /// The health figures for the month just ended, null until loaded.
    /// </summary>
    public HealthFigures? Health { get; init; }

    /// <summary>
    /// The saved views the user pinned, each over its own dates rather than the range.
    /// </summary>
    public List<PinnedViewTotals> PinnedViews { get; init; } = [];

    /// <summary>
    /// Money in less money out over the range.
    /// </summary>
    [JsonIgnore]
    public decimal Net => (Spent?.TotalIn ?? 0) + (Spent?.TotalOut ?? 0);

    /// <summary>
    /// Whether every one of <paramref name="parts"/> is loaded.
    /// </summary>
    /// <param name="parts">The parts.</param>
    public bool HasLoaded(IEnumerable<DashboardPart> parts) => parts.All(Loaded.Contains);
}
