namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// The scheduled backup's settings as the Backups page shows them, without the password.
/// </summary>
/// <param name="Keep">How many backups are kept.</param>
/// <param name="HasPassword">Whether a password is saved.</param>
public sealed record BackupSettingsSummary(int Keep, bool HasPassword);
