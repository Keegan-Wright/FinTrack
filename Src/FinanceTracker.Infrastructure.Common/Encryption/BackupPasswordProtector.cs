using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// AES-256-GCM for the scheduled backup's zip password, and HMAC-SHA256 tags for the settings it's saved with, each
/// under keys derived from the <see cref="BackupKeyring"/> for that use alone, see <see cref="DerivedKeyring"/>. Both
/// are stored as <c>{keyId}:{base64}</c>, the password's Base64 being <c>nonce | ciphertext | tag</c> with the row's
/// id, 4 bytes little endian, as the associated data.
/// </summary>
/// <remarks>
/// Not registered by attribute, as the backup key ring is only configured when backups are turned on.
/// </remarks>
public sealed class BackupPasswordProtector : IBackupPasswordProtector
{
    private const char KeyIdSeparator = ':';
    private const string What = "backup password";

    private static readonly byte[] PasswordKeyInfo = "FinTrack backup password v1"u8.ToArray();
    private static readonly byte[] IntegrityKeyInfo = "FinTrack backup integrity v1"u8.ToArray();

    private readonly DerivedKeyring _passwordKeys;
    private readonly DerivedKeyring _integrityKeys;

    /// <param name="backupKeyring">The backup key ring.</param>
    /// <exception cref="ArgumentException">The current key isn't in the key ring, or a key is the wrong size.
    /// </exception>
    public BackupPasswordProtector(BackupKeyring backupKeyring)
    {
        ArgumentNullException.ThrowIfNull(backupKeyring);
        _passwordKeys = new DerivedKeyring(backupKeyring.Configuration, PasswordKeyInfo);
        _integrityKeys = new DerivedKeyring(backupKeyring.Configuration, IntegrityKeyInfo);
    }

    /// <inheritdoc/>
    public int CurrentKeyId => _passwordKeys.CurrentKeyId;

    /// <inheritdoc/>
    public string Protect(string password, int settingsId)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
        byte[] payload = new byte[passwordBytes.Length + AesGcmPayload.Overhead];

        try
        {
            AesGcmPayload.Seal(_passwordKeys.Current, passwordBytes, payload, AssociatedData(settingsId));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }

        return WithKeyId(CurrentKeyId, payload);
    }

    /// <inheritdoc/>
    public string Unprotect(string stored, int settingsId)
    {
        (int keyId, byte[] payload) = Split(stored);
        byte[] key = _passwordKeys.For(keyId, What);

        byte[] passwordBytes = AesGcmPayload.Open(key, payload, AssociatedData(settingsId), What);

        try
        {
            // A string can't be wiped, the zip takes the password as one
            return Encoding.UTF8.GetString(passwordBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    /// <inheritdoc/>
    public int KeyIdOf(string stored) => Split(stored).KeyId;

    /// <inheritdoc/>
    public string ComputeTag(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return WithKeyId(CurrentKeyId, HMACSHA256.HashData(_integrityKeys.Current, content));
    }

    /// <inheritdoc/>
    public bool IsTagValid(string tag, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(content);

        if (!TrySplit(tag, out int keyId, out byte[] given) || _integrityKeys.Find(keyId) is not { } key)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(given, HMACSHA256.HashData(key, content));
    }

    /// <summary>
    /// The row's id as the password's associated data, so it can't be copied into another row.
    /// </summary>
    /// <param name="settingsId">The row's id.</param>
    private static byte[] AssociatedData(int settingsId)
    {
        byte[] data = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(data, settingsId);

        return data;
    }

    /// <summary>
    /// <paramref name="bytes"/> as stored, after the key's id.
    /// </summary>
    /// <param name="keyId">The key's id.</param>
    /// <param name="bytes">The payload or tag.</param>
    private static string WithKeyId(int keyId, byte[] bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{keyId}{KeyIdSeparator}{Convert.ToBase64String(bytes)}");

    /// <summary>
    /// A stored value's key id and bytes.
    /// </summary>
    /// <param name="stored">The value as stored.</param>
    /// <exception cref="CryptographicException">It isn't in the stored format.</exception>
    private static (int KeyId, byte[] Bytes) Split(string stored)
    {
        if (!TrySplit(stored, out int keyId, out byte[] bytes))
        {
            throw new CryptographicException($"The {What} isn't in the encrypted format.");
        }

        return (keyId, bytes);
    }

    /// <summary>
    /// Reads a stored value's key id and bytes.
    /// </summary>
    /// <param name="stored">The value as stored.</param>
    /// <param name="keyId">The key's id.</param>
    /// <param name="bytes">The payload or tag.</param>
    /// <returns>Whether it's in the stored format.</returns>
    private static bool TrySplit(string? stored, out int keyId, out byte[] bytes)
    {
        keyId = 0;
        bytes = [];

        int separator = stored?.IndexOf(KeyIdSeparator, StringComparison.Ordinal) ?? -1;

        if (separator <= 0 ||
            !int.TryParse(stored.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out keyId))
        {
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(stored![(separator + 1)..]);

            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
