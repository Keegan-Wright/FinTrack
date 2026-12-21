using System.Security.Cryptography;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// AES-256-GCM's output as the app stores it, <c>nonce (12) | ciphertext | tag (16)</c>, with a random nonce each time
/// so equal content never looks equal at rest.
/// </summary>
internal static class AesGcmPayload
{
    /// <summary>
    /// The nonce's size, in bytes.
    /// </summary>
    public const int NonceSize = 12;

    /// <summary>
    /// The tag's size, in bytes.
    /// </summary>
    public const int TagSize = 16;

    /// <summary>
    /// How much longer a payload is than its content.
    /// </summary>
    public const int Overhead = NonceSize + TagSize;

    /// <summary>
    /// Encrypts <paramref name="content"/> into <paramref name="payload"/>, which is <see cref="Overhead"/> bytes
    /// longer.
    /// </summary>
    /// <param name="key">The derived key.</param>
    /// <param name="content">What's encrypted.</param>
    /// <param name="payload">Where the nonce, ciphertext and tag go.</param>
    /// <param name="associatedData">What the tag covers besides the content, empty for nothing.</param>
    public static void Seal(byte[] key, ReadOnlySpan<byte> content, Span<byte> payload,
        ReadOnlySpan<byte> associatedData)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(payload.Length, content.Length + Overhead);

        Span<byte> nonce = payload[..NonceSize];
        RandomNumberGenerator.Fill(nonce);
        using AesGcm aes = new(key, TagSize);

        aes.Encrypt(nonce, content, payload.Slice(NonceSize, content.Length), payload[(NonceSize + content.Length)..],
            associatedData);
    }

    /// <summary>
    /// Decrypts a payload written by <see cref="Seal"/>.
    /// </summary>
    /// <param name="key">The derived key it was written with.</param>
    /// <param name="payload">The nonce, ciphertext and tag.</param>
    /// <param name="associatedData">What the tag covers besides the content, as when it was written.</param>
    /// <param name="what">What was written, for the message, e.g. <c>file</c>.</param>
    /// <exception cref="CryptographicException">It's too short, was changed, or the key or associated data differ.
    /// </exception>
    public static byte[] Open(byte[] key, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> associatedData, string what)
    {
        if (payload.Length < Overhead)
        {
            throw new CryptographicException($"The {what} isn't in the encrypted format.");
        }

        int contentLength = payload.Length - Overhead;
        byte[] content = new byte[contentLength];

        using AesGcm aes = new(key, TagSize);

        aes.Decrypt(payload[..NonceSize], payload.Slice(NonceSize, contentLength),
            payload[(NonceSize + contentLength)..], content, associatedData);

        return content;
    }
}
