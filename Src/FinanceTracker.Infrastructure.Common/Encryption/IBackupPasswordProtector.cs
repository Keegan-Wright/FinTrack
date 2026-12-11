namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// Encrypts the scheduled backup's zip password under the <see cref="BackupKeyring"/>, and tags the settings it's saved
/// with, so a scheduled job can read it back and a change made outside the app is caught.
/// </summary>
public interface IBackupPasswordProtector
{
    /// <summary>
    /// The key new passwords and tags are written with.
    /// </summary>
    int CurrentKeyId { get; }

    /// <summary>
    /// Encrypts <paramref name="password"/> with the current key, bound to <paramref name="settingsId"/> so it can't be
    /// read back as another row's.
    /// </summary>
    /// <param name="password">The zip password.</param>
    /// <param name="settingsId">The id of the row it's saved in.</param>
    string Protect(string password, int settingsId);

    /// <summary>
    /// Decrypts a password written by <see cref="Protect"/> under any key in the key ring.
    /// </summary>
    /// <param name="stored">The password as stored.</param>
    /// <param name="settingsId">The id of the row it's saved in.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">It was changed, is another row's, or its
    /// key isn't in the key ring.</exception>
    string Unprotect(string stored, int settingsId);

    /// <summary>
    /// The key a stored password or tag was written with, so one under an older key can be written again.
    /// </summary>
    /// <param name="stored">The password or tag as stored.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">It isn't in the stored format.
    /// </exception>
    int KeyIdOf(string stored);

    /// <summary>
    /// The settings' integrity tag over <paramref name="content"/>, an HMAC under the current key.
    /// </summary>
    /// <param name="content">What the tag covers.</param>
    string ComputeTag(byte[] content);

    /// <summary>
    /// Whether <paramref name="tag"/> is the tag of <paramref name="content"/> under the key it names. Compared in fixed
    /// time.
    /// </summary>
    /// <param name="tag">The stored tag.</param>
    /// <param name="content">What the tag should cover, worked out from the row as loaded.</param>
    bool IsTagValid(string tag, byte[] content);
}
