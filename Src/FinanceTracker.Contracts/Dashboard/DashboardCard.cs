namespace FinanceTracker.Contracts.Dashboard;

/// <summary>
/// A card on the dashboard, in the order a new user sees them. Kept by name in a saved layout, so renaming one
/// loses where users put it.
/// </summary>
public enum DashboardCard
{
    /// <summary>
    /// Money in and out, the net, and the total balance.
    /// </summary>
    Summary = 0,

    /// <summary>
    /// What's safe to spend until payday.
    /// </summary>
    SafeToSpend = 1,

    /// <summary>
    /// The health figures, e.g. the savings rate.
    /// </summary>
    Health = 2,

    /// <summary>
    /// Ticking off payday's money as it moves, until it all has.
    /// </summary>
    PaydayAllocation = 3,

    /// <summary>
    /// The saved views the user pinned.
    /// </summary>
    PinnedViews = 4,

    /// <summary>
    /// Money in and out per day.
    /// </summary>
    CashFlow = 5,

    /// <summary>
    /// Money out by tag.
    /// </summary>
    TopSpending = 6,

    /// <summary>
    /// Net worth over the range.
    /// </summary>
    NetWorth = 7,

    /// <summary>
    /// Each account's balance.
    /// </summary>
    Accounts = 8,

    /// <summary>
    /// Bills and payments coming up.
    /// </summary>
    UpcomingPayments = 9,

    /// <summary>
    /// This month's budgets.
    /// </summary>
    Budgets = 10,

    /// <summary>
    /// Savings goals and how far along each is.
    /// </summary>
    SavingsGoals = 11
}
