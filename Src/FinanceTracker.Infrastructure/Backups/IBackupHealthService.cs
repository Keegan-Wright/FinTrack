namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// How scheduled backups are going. A failed backup or check is recorded here and admins are told, once until a check
/// passes again.
/// </summary>
public interface IBackupHealthService
{
    /// <summary>
    /// How they're going, null before anything was recorded.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<BackupHealth?> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Records that a backup failed, after its last retry, and tells admins unless they were told since backups last
    /// worked.
    /// </summary>
    /// <param name="problem">What went wrong, as admins are told it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RecordFailureAsync(string problem, CancellationToken cancellationToken);

    /// <summary>
    /// Records a check of the newest backup. A failed one is recorded as <see cref="RecordFailureAsync"/> records a
    /// failure, and a passed one means backups are working again.
    /// </summary>
    /// <param name="result">What the check found.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RecordCheckAsync(BackupCheckResult result, CancellationToken cancellationToken);

    /// <summary>
    /// Gives FinTrack's backup gauges the newest backup and whether backups need attention, so they read right from
    /// the first export rather than after the next backup or check. Run at startup.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ReportMetricsAsync(CancellationToken cancellationToken);
}
