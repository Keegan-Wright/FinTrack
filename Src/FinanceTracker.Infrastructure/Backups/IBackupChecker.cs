namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Checks the newest scheduled backup could be restored from, without restoring it.
/// </summary>
public interface IBackupChecker
{
    /// <summary>
    /// Opens the newest backup with the saved password and reads everything in it. Every file's encryption is
    /// verified, pg_restore lists its dump, its keys are the server's and its manifest is sound. It also fails when
    /// there's no backup, or the newest is older than the schedule says it should be.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<BackupCheckResult> CheckAsync(CancellationToken cancellationToken);
}
