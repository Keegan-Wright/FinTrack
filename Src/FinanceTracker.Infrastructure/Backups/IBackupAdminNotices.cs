namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Tells every admin that backups need attention, as a backup belongs to the whole instance.
/// </summary>
public interface IBackupAdminNotices
{
    /// <summary>
    /// Raises the notification for each admin an admin hasn't locked, once for each time backups start failing.
    /// </summary>
    /// <param name="failingSince">When backups started needing attention, in UTC, so a later run of failures is told
    /// too.</param>
    /// <param name="problem">What's wrong.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task NotifyAsync(DateTime failingSince, string problem, CancellationToken cancellationToken);
}
