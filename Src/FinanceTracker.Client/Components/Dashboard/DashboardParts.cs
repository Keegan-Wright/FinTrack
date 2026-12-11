using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// Which loads each dashboard card is drawn from. A test fails if a card has none.
/// </summary>
public static class DashboardParts
{
    /// <summary>
    /// The parts that change with the date range. The rest stay as they are when it changes.
    /// </summary>
    public static IReadOnlySet<DashboardPart> FollowTheRange { get; } =
        new HashSet<DashboardPart> { DashboardPart.Totals, DashboardPart.Transactions, DashboardPart.NetWorth };

    /// <summary>
    /// The parts <paramref name="card"/> is drawn from.
    /// </summary>
    /// <param name="card">The card.</param>
    public static IReadOnlyList<DashboardPart> For(DashboardCard card)
    {
        switch (card)
        {
            case DashboardCard.Summary:
                return [DashboardPart.Totals, DashboardPart.Accounts, DashboardPart.HouseholdIncome];
            case DashboardCard.SafeToSpend:
                return [DashboardPart.Forecast];
            case DashboardCard.Health:
                return [DashboardPart.Health];
            case DashboardCard.PaydayAllocation:
                return [DashboardPart.PaydayAllocation];
            case DashboardCard.PinnedViews:
                return [DashboardPart.PinnedViews];
            case DashboardCard.CashFlow:
            case DashboardCard.TopSpending:
                return [DashboardPart.Transactions];
            case DashboardCard.NetWorth:
                return [DashboardPart.NetWorth];
            case DashboardCard.Accounts:
                return [DashboardPart.Accounts];
            case DashboardCard.UpcomingPayments:
                return [DashboardPart.UpcomingPayments];
            case DashboardCard.Budgets:
                return [DashboardPart.Budgets];
            case DashboardCard.SavingsGoals:
                return [DashboardPart.SavingsGoals];
            default:
                throw new ArgumentOutOfRangeException(nameof(card), card, "A card with no parts.");
        }
    }

    /// <summary>
    /// Every part <paramref name="cards"/> need, each once.
    /// </summary>
    /// <param name="cards">The cards.</param>
    public static HashSet<DashboardPart> For(IEnumerable<DashboardCard> cards) => cards.SelectMany(For).ToHashSet();
}
