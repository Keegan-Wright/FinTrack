using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// What the dashboard editor says about a card, and how wide it is, see <see cref="DashboardCardCatalogue"/>.
/// </summary>
/// <param name="Card">The card.</param>
/// <param name="Title">Its title, as the card shows it.</param>
/// <param name="Description">What it shows, and when if not always.</param>
/// <param name="Medium">Its width out of 12 from tablet width.</param>
/// <param name="Large">Its width out of 12 on a desktop.</param>
public sealed record DashboardCardInfo(DashboardCard Card, string Title, string Description, int Medium, int Large);
