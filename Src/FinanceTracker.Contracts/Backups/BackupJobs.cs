namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// The backup jobs' names, as the Backups page hears of them changing and asks for them to run.
/// </summary>
public static class BackupJobs
{
    /// <summary>
    /// Backs up the whole instance to the backup folder.
    /// </summary>
    public const string Backup = "RunScheduledBackupAsync";

    /// <summary>
    /// Checks the newest backup could be restored from.
    /// </summary>
    public const string Check = "CheckScheduledBackupAsync";
}
