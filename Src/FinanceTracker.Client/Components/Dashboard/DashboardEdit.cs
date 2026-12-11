namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// What the dashboard editor closes with.
/// </summary>
/// <param name="Arrangement">The cards in their new order, and which are shown.</param>
/// <param name="Pins">The saved views pinned or unpinned, by id, only those changed.</param>
public sealed record DashboardEdit(DashboardArrangement Arrangement, IReadOnlyDictionary<Guid, bool> Pins);
