namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// Encrypts and decrypts files kept outside the database, e.g. documents, with the keyring.
/// </summary>
public interface IFileEncryptionService
{
    /// <summary>
    /// The key new files are encrypted with.
    /// </summary>
    int CurrentKeyId { get; }

    /// <summary>
    /// Encrypts <paramref name="content"/> with the current key, bound to <paramref name="fileId"/> so it can't be
    /// read back as another file.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <param name="fileId">The id the file is kept under.</param>
    byte[] Encrypt(ReadOnlySpan<byte> content, Guid fileId);

    /// <summary>
    /// Decrypts a file written by <see cref="Encrypt"/> under any key in the keyring.
    /// </summary>
    /// <param name="stored">The file as stored.</param>
    /// <param name="fileId">The id the file is kept under.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The file was tampered with, is another
    /// file's, or its key isn't in the keyring.</exception>
    byte[] Decrypt(ReadOnlySpan<byte> stored, Guid fileId);

    /// <summary>
    /// The key a stored file was encrypted with, so files under an older key can be found and encrypted again.
    /// </summary>
    /// <param name="stored">The file as stored, or at least its first 8 bytes.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">It isn't in the encrypted format.
    /// </exception>
    int KeyIdOf(ReadOnlySpan<byte> stored);
}
