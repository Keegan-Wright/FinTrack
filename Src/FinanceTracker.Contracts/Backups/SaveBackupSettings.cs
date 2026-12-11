namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// Changes to scheduled backups, how many are kept and the password. When they run is the backup job's schedule, set
/// on the Automation page. Validated by <see cref="Validation.SaveBackupSettingsValidator"/>.
/// </summary>
public sealed class SaveBackupSettings
{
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
