namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// How often scheduled backups run.
/// </summary>
public enum BackupFrequency
{
    /// <summary>
    /// Every day at the time set.
    /// </summary>
    Daily = 0,

    /// <summary>
    /// Once a week, on the day and at the time set.
    /// </summary>
    Weekly = 1,

    /// <summary>
    /// A schedule set on the Automation page that isn't daily or weekly, kept until changed here.
    /// </summary>
    Custom = 2
}
