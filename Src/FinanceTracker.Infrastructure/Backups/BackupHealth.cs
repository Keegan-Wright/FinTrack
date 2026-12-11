namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// How scheduled backups are going, as <see cref="IBackupHealthService"/> reads it.
/// </summary>
/// <param name="FailingSince">When they started needing attention, in UTC, null while they're working.</param>
/// <param name="Problem">What was last wrong, null while they're working.</param>
/// <param name="CheckedAt">When the newest backup was last checked, in UTC, null before the first check.</param>
/// <param name="CheckedBackup">The backup last checked, null when there was none to check.</param>
/// <param name="CheckPassed">Whether the last check passed.</param>
public sealed record BackupHealth(
    DateTime? FailingSince,
    string? Problem,
    DateTime? CheckedAt,
    string? CheckedBackup,
    bool CheckPassed);
