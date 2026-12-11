namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Keeps the scheduled backup's settings, its zip password encrypted under the backup key ring, for the job to read
/// back.
/// </summary>
public interface IBackupSettingsService
{
    /// <summary>
    /// The saved settings, null when none have been saved yet.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="BackupSettingsTamperedException">The saved settings don't match their tag.</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The password can't be decrypted, e.g. its
    /// key isn't in the backup key ring.</exception>
    Task<BackupSettings?> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// How many are kept and whether a password is saved, without decrypting it, null when nothing's been saved yet.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<BackupSettingsSummary?> GetSummaryAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves how many are kept and, when given, a new password.
    /// </summary>
    /// <param name="password">The new zip password, or null to keep the saved one.</param>
    /// <param name="keep">How many backups are kept.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">No password is saved and none was given.</exception>
    /// <exception cref="BackupSettingsTamperedException">The saved settings don't match their tag and no new
    /// password was given, which would replace them.</exception>
    Task SaveAsync(string? password, int keep, CancellationToken cancellationToken);
}
