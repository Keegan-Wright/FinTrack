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

    /// <summary>
    /// When the newest backup was last checked, in the server's local time, null before the first check.
    /// </summary>
    public DateTime? LastChecked { get; init; }

    /// <summary>
    /// The backup last checked, null when there was none to check.
    /// </summary>
    public string? LastCheckedBackup { get; init; }

    /// <summary>
    /// Whether the last check passed.
    /// </summary>
    public bool LastCheckPassed { get; init; }

    /// <summary>
    /// What's wrong with backups, from a failed backup or check, null while they're working.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// Since when backups have needed attention, in the server's local time, null while they're working.
    /// </summary>
    public DateTime? FailingSince { get; init; }
}
