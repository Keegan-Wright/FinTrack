namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Where scheduled backups are written. Backups are off unless a folder is configured.
/// </summary>
/// <param name="Folder">The folder, null when backups are off.</param>
public sealed record BackupStorageSettings(string? Folder)
{
    /// <summary>
    /// Whether scheduled backups are turned on.
    /// </summary>
    public bool IsEnabled => Folder is not null;

    /// <summary>
    /// The settings from the configured folder.
    /// </summary>
    /// <param name="configured">The configured folder, null or blank for none.</param>
    public static BackupStorageSettings From(string? configured) =>
        new(string.IsNullOrWhiteSpace(configured) ? null : configured);
}
