using System.Buffers.Binary;
using System.Security.Cryptography;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// AES-256-GCM for whole files, as <see cref="ColumnEncryptionService"/> is for values, under keys derived for files
/// alone, see <see cref="DerivedKeyring"/>. A stored file is
/// <c>FTF1 | keyId (4 bytes, little endian) | nonce (12) | ciphertext | tag (16)</c>. The file's id and the header are
/// the associated data, so a file can't be passed off as another, or its header changed, without failing to decrypt.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IFileEncryptionService>]
public sealed class FileEncryptionService : IFileEncryptionService
{
    private const int KeyIdSize = 4;
    private const string What = "file";

    // The format's marker and version, so a file that isn't one of these is told apart rather than misread
    private static readonly byte[] FormatMarker = "FTF1"u8.ToArray();
    private static readonly int HeaderSize = FormatMarker.Length + KeyIdSize;
    private static readonly byte[] FileKeyInfo = "FinTrack file encryption v1"u8.ToArray();

    private readonly DerivedKeyring _keys;

    /// <param name="encryptionConfiguration">The keyring.</param>
    /// <exception cref="ArgumentException">The current key isn't in the keyring, or a key is the wrong size.
    /// </exception>
    public FileEncryptionService(EncryptionConfiguration encryptionConfiguration) =>
        _keys = new DerivedKeyring(encryptionConfiguration, FileKeyInfo);

    /// <inheritdoc/>
    public int CurrentKeyId => _keys.CurrentKeyId;

    /// <inheritdoc/>
    public byte[] Encrypt(ReadOnlySpan<byte> content, Guid fileId)
    {
        byte[] stored = new byte[HeaderSize + content.Length + AesGcmPayload.Overhead];
        FormatMarker.CopyTo(stored, 0);

        BinaryPrimitives.WriteInt32LittleEndian(stored.AsSpan(FormatMarker.Length, KeyIdSize), CurrentKeyId);

        AesGcmPayload.Seal(_keys.Current, content, stored.AsSpan(HeaderSize),
            AssociatedData(stored.AsSpan(0, HeaderSize), fileId));

        return stored;
    }

    /// <inheritdoc/>
    public byte[] Decrypt(ReadOnlySpan<byte> stored, Guid fileId)
    {
        byte[] key = _keys.For(KeyIdOf(stored), What);

        return AesGcmPayload.Open(key, stored[HeaderSize..], AssociatedData(stored[..HeaderSize], fileId), What);
    }

    /// <inheritdoc/>
    public int KeyIdOf(ReadOnlySpan<byte> stored)
    {
        if (stored.Length < HeaderSize || !stored.StartsWith(FormatMarker))
        {
            throw new CryptographicException($"The {What} isn't in the encrypted format.");
        }

        return BinaryPrimitives.ReadInt32LittleEndian(stored.Slice(FormatMarker.Length, KeyIdSize));
    }

    /// <summary>
    /// The header then the file's id, what the tag covers besides the content.
    /// </summary>
    /// <param name="header">The stored file's header.</param>
    /// <param name="fileId">The id the file is kept under.</param>
    private static byte[] AssociatedData(ReadOnlySpan<byte> header, Guid fileId)
    {
        byte[] data = new byte[header.Length + 16];

        header.CopyTo(data);
        fileId.TryWriteBytes(data.AsSpan(header.Length));

        return data;
    }
}
