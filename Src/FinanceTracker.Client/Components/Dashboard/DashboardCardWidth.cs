namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// How wide a card is drawn, out of 12, see <see cref="DashboardCardWidths"/>.
/// </summary>
/// <param name="Medium">From tablet width.</param>
/// <param name="Large">On a desktop.</param>
public sealed record DashboardCardWidth(int Medium, int Large);
