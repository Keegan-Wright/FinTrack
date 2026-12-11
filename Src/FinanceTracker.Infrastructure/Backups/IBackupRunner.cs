using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Makes one scheduled backup of the whole instance, then removes the oldest past the number kept.
/// </summary>
public interface IBackupRunner
{
    /// <summary>
    /// Makes a backup.
    /// </summary>
    /// <param name="cancellationToken">Stops the work, removing what was written.</param>
    /// <returns>The backup made.</returns>
    /// <exception cref="BackupFailedException">It couldn't be made, with why.</exception>
    Task<BackupFile> RunAsync(CancellationToken cancellationToken);
}
