namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Keeps the scheduled backup's zip password, encrypted under the backup key ring, for the job to read back.
/// </summary>
public interface IBackupPasswordStore
{
    /// <summary>
    /// Whether a password has been saved.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<bool> HasPasswordAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves <paramref name="password"/>, replacing any saved before.
    /// </summary>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task SavePasswordAsync(string password, CancellationToken cancellationToken);

    /// <summary>
    /// The saved password, null when none has been saved.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="BackupSettingsTamperedException">The saved settings don't match their tag.</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The password can't be decrypted, e.g. its
    /// key isn't in the backup key ring.</exception>
    Task<string?> GetPasswordAsync(CancellationToken cancellationToken);
}
