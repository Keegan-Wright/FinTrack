namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// When the backup job runs, as its Quartz trigger says, for telling a missing backup from one not due yet.
/// </summary>
/// <param name="HasRun">Whether it has run at least once.</param>
/// <param name="IsPaused">Whether it's paused on the Automation page, so backups only run when asked to.</param>
/// <param name="Interval">The time between its runs, null when it can't be told, e.g. it's paused.</param>
public sealed record BackupJobTiming(bool HasRun, bool IsPaused, TimeSpan? Interval);
