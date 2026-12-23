using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <inheritdoc cref="ICacheEncryptionService"/>
/// <remarks>
/// AES-256-GCM under a key of its own, derived with HKDF-SHA256 from each keyring key. An entry is the key id, then
/// the nonce, ciphertext and tag. The key id and the cache key are authenticated, so an entry moved to another key
/// fails to decrypt rather than giving another user's figures.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<ICacheEncryptionService>]
public sealed class CacheEncryptionService : ICacheEncryptionService
{
    private const int KeyIdSize = 4;
    private const string What = "cache entry";

    private static readonly byte[] CacheKeyInfo = "FinTrack cache encryption v1"u8.ToArray();

    private readonly DerivedKeyring _keys;

    /// <param name="encryptionConfiguration">The keyring.</param>
    public CacheEncryptionService(EncryptionConfiguration encryptionConfiguration) =>
        _keys = new DerivedKeyring(encryptionConfiguration, CacheKeyInfo);

    /// <inheritdoc/>
    public byte[] Encrypt(ReadOnlySpan<byte> content, string cacheKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(cacheKey);

        byte[] stored = new byte[KeyIdSize + content.Length + AesGcmPayload.Overhead];
        BinaryPrimitives.WriteInt32LittleEndian(stored.AsSpan(0, KeyIdSize), _keys.CurrentKeyId);

        AesGcmPayload.Seal(_keys.Current, content, stored.AsSpan(KeyIdSize),
            AssociatedData(stored.AsSpan(0, KeyIdSize), cacheKey));

        return stored;
    }

    /// <inheritdoc/>
    public byte[] Decrypt(ReadOnlySpan<byte> stored, string cacheKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(cacheKey);

        if (stored.Length < KeyIdSize + AesGcmPayload.Overhead)
        {
            throw new CryptographicException($"The {What} isn't in the encrypted format.");
        }

        byte[] key = _keys.For(BinaryPrimitives.ReadInt32LittleEndian(stored[..KeyIdSize]), What);

        return AesGcmPayload.Open(key, stored[KeyIdSize..], AssociatedData(stored[..KeyIdSize], cacheKey), What);
    }

    /// <summary>
    /// The key id followed by the cache key, both authenticated with the content.
    /// </summary>
    /// <param name="keyId">The key id as stored.</param>
    /// <param name="cacheKey">The entry's key.</param>
    private static byte[] AssociatedData(ReadOnlySpan<byte> keyId, string cacheKey)
    {
        byte[] data = new byte[keyId.Length + Encoding.UTF8.GetByteCount(cacheKey)];
        keyId.CopyTo(data);
        Encoding.UTF8.GetBytes(cacheKey, data.AsSpan(keyId.Length));

        return data;
    }
}
