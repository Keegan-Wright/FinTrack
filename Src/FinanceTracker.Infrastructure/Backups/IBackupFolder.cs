using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// The folder scheduled backups are written to. It names them, lists them and removes the oldest.
/// </summary>
public interface IBackupFolder
{
    /// <summary>
    /// The backups in the folder, newest first. Only files named as backups count, anything else in it is left be.
    /// </summary>
    IReadOnlyList<BackupFile> List();

    /// <summary>
    /// The newest backup, null when there's none.
    /// </summary>
    FolderBackup? Newest();

    /// <summary>
    /// Where a backup made at <paramref name="madeAt"/> is written while it's being made, and where it goes once it's
    /// finished, so a half written one never looks like a backup.
    /// </summary>
    /// <param name="madeAt">When it's made, in UTC.</param>
    BackupPaths PathsFor(DateTime madeAt);

    /// <summary>
    /// Removes backups half written by a run that didn't finish.
    /// </summary>
    /// <returns>How many were removed.</returns>
    int RemoveUnfinished();

    /// <summary>
    /// Removes the oldest backups past <paramref name="keep"/>.
    /// </summary>
    /// <param name="keep">How many to keep.</param>
    /// <returns>How many were removed.</returns>
    int RemoveOldest(int keep);
}
