namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// One of the loads the dashboard's cards are drawn from, see <see cref="DashboardParts"/>. Only those a shown card
/// needs are loaded, each on its own, so a card draws as soon as its parts arrive.
/// </summary>
public enum DashboardPart
{
    /// <summary>
    /// Money in and out over the range, and over the range before it for the trends.
    /// </summary>
    Totals,

    /// <summary>
    /// Each account and its balance.
    /// </summary>
    Accounts,

    /// <summary>
    /// What the household takes home a month.
    /// </summary>
    HouseholdIncome,

    /// <summary>
    /// The range's transactions, for the charts.
    /// </summary>
    Transactions,

    /// <summary>
    /// The forecast, for what's safe to spend.
    /// </summary>
    Forecast,

    /// <summary>
    /// The health figures.
    /// </summary>
    Health,

    /// <summary>
    /// This payday's allocation.
    /// </summary>
    PaydayAllocation,

    /// <summary>
    /// The pinned saved views and what each matches.
    /// </summary>
    PinnedViews,

    /// <summary>
    /// Net worth from the range's start.
    /// </summary>
    NetWorth,

    /// <summary>
    /// Bills and payments coming up.
    /// </summary>
    UpcomingPayments,

    /// <summary>
    /// This month's budgets.
    /// </summary>
    Budgets,

    /// <summary>
    /// The savings goals.
    /// </summary>
    SavingsGoals
}
