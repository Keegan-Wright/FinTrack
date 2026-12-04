namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// Keeps the current user's payday record up to date after a sync, see <see cref="PaydayAllocationWorkings"/>.
/// </summary>
public interface IPaydayAllocationSyncService
{
    /// <summary>
    /// Works the user's allocation out for the current payday, starting its record on a new payday, and ticks off
    /// the lines whose money was seen moving. Run after transfers are matched, so it sees where money went.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether the record changed, false when there's no allocation set up.</returns>
    Task<bool> RefreshAsync(CancellationToken cancellationToken);
}
