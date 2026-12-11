using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// How the signed in user arranged their dashboard, the same on every device.
/// </summary>
public interface IDashboardLayoutService
{
    /// <summary>
    /// The user's layout, with both lists empty until they change it. Cards the app no longer has are left out.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<DashboardCards> GetLayoutAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Keeps the user's layout. Validate it with <see cref="Validation.DashboardCardsValidator"/> first.
    /// </summary>
    /// <param name="layout">The cards in order, and those hidden.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The layout as kept.</returns>
    Task<DashboardCards> SaveLayoutAsync(DashboardCards layout, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets the user's layout, so the dashboard goes back to how a new user sees it.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ResetLayoutAsync(CancellationToken cancellationToken);
}
