namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// How a check of the newest backup went.
/// </summary>
public enum BackupCheckOutcome
{
    /// <summary>
    /// It opened with the saved password and everything in it could be read.
    /// </summary>
    Passed = 0,

    /// <summary>
    /// Something's wrong, which admins are told.
    /// </summary>
    Failed = 1,

    /// <summary>
    /// There's no backup yet and none was due, e.g. backups were only just turned on.
    /// </summary>
    NothingToCheck = 2
}
