namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// Encrypts what the app keeps in its memory cache, so a cached result is as protected as the columns it came from.
/// Each entry is bound to its cache key, which holds the user's id, so it can't be read back under another key.
/// </summary>
public interface ICacheEncryptionService
{
    /// <summary>
    /// Encrypts <paramref name="content"/> for the entry at <paramref name="cacheKey"/>.
    /// </summary>
    /// <param name="content">What to keep, read once and not held.</param>
    /// <param name="cacheKey">The entry's key, authenticated with the content.</param>
    /// <returns>The key id, nonce, ciphertext and tag.</returns>
    byte[] Encrypt(ReadOnlySpan<byte> content, string cacheKey);

    /// <summary>
    /// Decrypts an entry kept at <paramref name="cacheKey"/>.
    /// </summary>
    /// <param name="stored">What <see cref="Encrypt"/> gave.</param>
    /// <param name="cacheKey">The key it's read from, which must be the key it was encrypted for.</param>
    /// <returns>The content.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// The entry was changed, encrypted for another key, or with a key no longer in the keyring.
    /// </exception>
    byte[] Decrypt(ReadOnlySpan<byte> stored, string cacheKey);
}
