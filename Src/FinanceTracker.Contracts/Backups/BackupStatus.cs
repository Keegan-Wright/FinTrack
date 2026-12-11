namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// Scheduled backups' settings and the backups made so far, for the Backups page.
/// </summary>
public sealed record BackupStatus
{
    /// <summary>
    /// Whether scheduled backups are turned on, by their folder being configured. Nothing else is filled in when
    /// they're off.
    /// </summary>
    public bool IsEnabled { get; init; }

    /// <summary>
    /// Whether a zip password has been saved. Backups don't run until one is.
    /// </summary>
    public bool HasPassword { get; init; }

    /// <summary>
    /// Whether the saved settings don't match their integrity tag, changed outside FinTrack or under a backup key
    /// that's gone. Backups don't run until the password is saved again.
    /// </summary>
    public bool SettingsRejected { get; init; }

    /// <summary>
    /// How many backups are kept.
    /// </summary>
    public int Keep { get; init; } = BackupKeepRules.Default;

    /// <summary>
    /// How often they run.
    /// </summary>
    public BackupFrequency Frequency { get; init; }

    /// <summary>
    /// The day a weekly backup runs on.
    /// </summary>
    public DayOfWeek Day { get; init; }

    /// <summary>
    /// The time they run at, in UTC as every job's schedule is.
    /// </summary>
    public TimeOnly Time { get; init; }

    /// <summary>
    /// The schedule as a Quartz cron expression, shown when it's <see cref="BackupFrequency.Custom"/>.
    /// </summary>
    public string? Expression { get; init; }

    /// <summary>
    /// Whether the job runs on its schedule, turned off on the Automation page.
    /// </summary>
    public bool IsScheduled { get; init; }

    /// <summary>
    /// When the next backup runs, in the server's local time, null when it isn't scheduled.
    /// </summary>
    public DateTime? NextRun { get; init; }

    /// <summary>
    /// The backups in the folder, newest first.
    /// </summary>
    public IReadOnlyList<BackupFile> Backups { get; init; } = [];
}
