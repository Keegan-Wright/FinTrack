namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// What a check of the newest backup found.
/// </summary>
/// <param name="Outcome">How it went.</param>
/// <param name="Backup">The backup checked, null when there was none.</param>
/// <param name="Problem">What's wrong, only when it failed.</param>
public sealed record BackupCheckResult(BackupCheckOutcome Outcome, string? Backup, string? Problem)
{
    /// <summary>
    /// The backup passed.
    /// </summary>
    /// <param name="backup">The backup checked.</param>
    public static BackupCheckResult Passed(string backup) => new(BackupCheckOutcome.Passed, backup, null);

    /// <summary>
    /// Something's wrong.
    /// </summary>
    /// <param name="backup">The backup checked, null when there was none.</param>
    /// <param name="problem">What, as admins are told it.</param>
    public static BackupCheckResult Failed(string? backup, string problem) =>
        new(BackupCheckOutcome.Failed, backup, problem);

    /// <summary>
    /// No backup yet, and none was due.
    /// </summary>
    public static BackupCheckResult NothingToCheck { get; } = new(BackupCheckOutcome.NothingToCheck, null, null);
}
