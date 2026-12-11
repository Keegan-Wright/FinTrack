using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// Every dashboard card, in the order a new user sees them. A test fails if a card is missing.
/// </summary>
public static class DashboardCardCatalogue
{
    private const int Full = 12;
    private const int Half = 6;

    /// <summary>
    /// Every card, in the order a new user sees them.
    /// </summary>
    public static IReadOnlyList<DashboardCardInfo> All { get; } =
    [
        new(DashboardCard.Summary, "Summary", "Money in and out, the net, and your total balance", Full, Full),
        new(DashboardCard.SafeToSpend, "Safe to spend", "What you can spend a day until payday", Full, Full),
        new(DashboardCard.Health, "Health",
            "Your savings rate, runway, bills and debts. Shows once there's a month to look back on", Full, Full),
        new(DashboardCard.PaydayAllocation, "Payday allocation",
            "Ticking off payday's money as it moves. Shows once it's set up, until it's all moved", Full, Full),
        new(DashboardCard.PinnedViews, "Pinned views", "The saved views you pin, with their totals", Full, Full),
        new(DashboardCard.CashFlow, "Cash flow", "Money in and out per day", Full, 8),
        new(DashboardCard.TopSpending, "Top spending", "Money out by tag", Full, 4),
        new(DashboardCard.NetWorth, "Net worth", "Your net worth over the dates chosen", Full, Full),
        new(DashboardCard.Accounts, "Accounts", "Each account's balance", Half, Half),
        new(DashboardCard.UpcomingPayments, "Upcoming payments", "Bills and payments coming up", Half, Half),
        new(DashboardCard.Budgets, "Budgets", "This month's budgets", Half, Half),
        new(DashboardCard.SavingsGoals, "Savings goals", "How far along each goal is", Half, Half)
    ];

    /// <summary>
    /// What's known about <paramref name="card"/>.
    /// </summary>
    /// <param name="card">The card.</param>
    public static DashboardCardInfo For(DashboardCard card) => All.Single(x => x.Card == card);
}
