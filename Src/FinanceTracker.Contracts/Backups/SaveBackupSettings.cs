namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// Changes to scheduled backups. Validated by <see cref="Validation.SaveBackupSettingsValidator"/>.
/// </summary>
public sealed class SaveBackupSettings
{
    /// <summary>
    /// How often they run, daily or weekly. Leave a <see cref="BackupFrequency.Custom"/> schedule as it is with
    /// <see cref="BackupFrequency.Custom"/>.
    /// </summary>
    public BackupFrequency Frequency { get; set; }

    /// <summary>
    /// The day a weekly backup runs on.
    /// </summary>
    public DayOfWeek Day { get; set; } = DayOfWeek.Sunday;

    /// <summary>
    /// The time they run at, in UTC.
    /// </summary>
    public TimeOnly Time { get; set; } = new(3, 0);

    /// <summary>
    /// How many backups are kept.
    /// </summary>
    public int Keep { get; set; } = BackupKeepRules.Default;

    /// <summary>
    /// A new zip password, or null to keep the saved one. Needed the first time.
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// <see cref="Password"/> typed again.
    /// </summary>
    public string? ConfirmPassword { get; set; }
}
