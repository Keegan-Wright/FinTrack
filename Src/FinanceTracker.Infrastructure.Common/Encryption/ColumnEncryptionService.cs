using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// AES-256-GCM column encryption over a keyring, with keys derived from each keyring key by HKDF-SHA256. Stored values
/// are <c>{keyId}:{base64(nonce | ciphertext | tag)}</c>. A random nonce per value means equal values don't look equal
/// when stored at rest. Tag means tampered values fail to decrypt. Blind indexes and row integrity tags are
/// HMAC-SHA256, each with their own derived key.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IColumnEncryptionService>]
public class ColumnEncryptionService : IColumnEncryptionService
{
    /// <summary>
    /// Separates a stored value's key id from its ciphertext.
    /// </summary>
    private const char KeyIdSeparator = ':';

    // Separate keys per purpose, derived from each keyring key with HKDF-SHA256
    private static readonly byte[] EncryptionKeyInfo = "FinTrack column encryption v1"u8.ToArray();
    private static readonly byte[] BlindIndexKeyInfo = "FinTrack blind index v1"u8.ToArray();
    private static readonly byte[] RowIntegrityKeyInfo = "FinTrack row integrity v1"u8.ToArray();

    private readonly DerivedKeyring _encryptionKeys;
    private readonly DerivedKeyring _blindIndexKeys;
    private readonly DerivedKeyring _rowIntegrityKeys;

    /// <param name="encryptionConfiguration">The keyring.</param>
    /// <exception cref="ArgumentException">The current key isn't in the keyring, or a key is the wrong size.
    /// </exception>
    public ColumnEncryptionService(EncryptionConfiguration encryptionConfiguration)
    {
        _encryptionKeys = new DerivedKeyring(encryptionConfiguration, EncryptionKeyInfo);
        _blindIndexKeys = new DerivedKeyring(encryptionConfiguration, BlindIndexKeyInfo);
        _rowIntegrityKeys = new DerivedKeyring(encryptionConfiguration, RowIntegrityKeyInfo);
        KeyringFingerprint = ComputeFingerprint(encryptionConfiguration);
    }

    /// <inheritdoc/>
    public int CurrentKeyId => _encryptionKeys.CurrentKeyId;

    /// <inheritdoc/>
    public string KeyringFingerprint { get; }

    /// <inheritdoc/>
    public string Encrypt<T>(T value)
    {
        string? plainText = PlainText.From(value);

        if (string.IsNullOrEmpty(plainText))
        {
            return string.Empty;
        }

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] payload = new byte[plainBytes.Length + AesGcmPayload.Overhead];

        try
        {
            AesGcmPayload.Seal(_encryptionKeys.Current, plainBytes, payload, associatedData: []);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"{CurrentKeyId}{KeyIdSeparator}{Convert.ToBase64String(payload)}");
    }

    /// <inheritdoc/>
    public T? Decrypt<T>(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText))
        {
            // An empty collection encrypts as [], so an empty value is a column a migration added with an empty
            // default. Those rows have none rather than null, which the domain's collections never are
            return IsJsonCollection(typeof(T)) ? FromPlainText<T>("[]") : default;
        }

        int separator = cipherText.IndexOf(KeyIdSeparator, StringComparison.Ordinal);

        if (separator <= 0 ||

            !int.TryParse(cipherText.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture,
                out int keyId))
        {
            throw new CryptographicException("The value isn't in the encrypted format.");
        }

        byte[] key = _encryptionKeys.For(keyId, "value");

        byte[] payload;

        try
        {
            payload = Convert.FromBase64String(cipherText[(separator + 1)..]);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException("The value isn't in the encrypted format.", ex);
        }

        byte[] plainBytes = AesGcmPayload.Open(key, payload, associatedData: [], "value");

        try
        {
            return FromPlainText<T>(Encoding.UTF8.GetString(plainBytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    /// <inheritdoc/>
    public string ComputeBlindIndex(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] valueBytes = Encoding.UTF8.GetBytes(value);

        try
        {
            return Convert.ToBase64String(HMACSHA256.HashData(_blindIndexKeys.Current, valueBytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(valueBytes);
        }
    }

    /// <inheritdoc/>
    public string ComputeRowTag(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        byte[] tag = HMACSHA256.HashData(_rowIntegrityKeys.Current, content);

        return string.Create(CultureInfo.InvariantCulture,
            $"{CurrentKeyId}{KeyIdSeparator}{Convert.ToBase64String(tag)}");
    }

    /// <inheritdoc/>
    public bool IsRowTagValid(string tag, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(content);

        int separator = tag.IndexOf(KeyIdSeparator, StringComparison.Ordinal);

        if (separator <= 0 ||

            !int.TryParse(tag.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out int keyId) ||
            _rowIntegrityKeys.Find(keyId) is not { } key)
        {
            return false;
        }

        byte[] given;

        try
        {
            given = Convert.FromBase64String(tag[(separator + 1)..]);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(given, HMACSHA256.HashData(key, content));
    }

    /// <summary>
    /// A hash of the keyring, which identifies it without revealing it.
    /// </summary>
    /// <param name="configuration">The keyring.</param>
    private static string ComputeFingerprint(EncryptionConfiguration configuration)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(configuration.CurrentKeyId));

        foreach ((int id, byte[] key) in configuration.Keys.OrderBy(static x => x.Key))
        {
            hash.AppendData(BitConverter.GetBytes(id));
            hash.AppendData(key);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>
    /// Whether a type is a collection, stored as JSON.
    /// </summary>
    /// <param name="type">The type.</param>
    private static bool IsJsonCollection(Type type) =>
        type != typeof(string) && type != typeof(byte[]) &&
        typeof(System.Collections.IEnumerable).IsAssignableFrom(type);

    /// <summary>
    /// A decrypted value read back as its type.
    /// </summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="plainText">The value as stored before encryption.</param>
    private static T FromPlainText<T>(string plainText)
    {
        if (typeof(T) == typeof(byte[]))
        {
            return (T)(object)Convert.FromBase64String(plainText);
        }

        if (typeof(T) == typeof(string))
        {
            return (T)(object)plainText;
        }

        Type targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

        return (T)ParsePlainText(plainText, targetType);
    }

    /// <summary>
    /// A decrypted value parsed as <paramref name="targetType"/>, in the invariant culture.
    /// </summary>
    /// <param name="plainText">The value as stored before encryption.</param>
    /// <param name="targetType">The value's type.</param>
    private static object ParsePlainText(string plainText, Type targetType)
    {
        if (targetType.IsEnum)
        {
            return Enum.Parse(targetType, plainText);
        }

        if (targetType == typeof(DateTime))
        {
            return DateTime.Parse(plainText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        }

        if (targetType == typeof(DateTimeOffset))
        {
            return DateTimeOffset.Parse(plainText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        }

        if (targetType == typeof(DateOnly))
        {
            return DateOnly.ParseExact(plainText, "O", CultureInfo.InvariantCulture);
        }

        if (targetType.IsArray)
        {
            return System.Text.Json.JsonSerializer.Deserialize(plainText, targetType)
                   ?? Array.CreateInstanceFromArrayType(targetType, 0);
        }

        if (targetType.IsGenericType || typeof(System.Collections.IEnumerable).IsAssignableFrom(targetType))
        {
            return System.Text.Json.JsonSerializer.Deserialize(plainText, targetType)
                   ?? throw new InvalidOperationException($"Failed to deserialize collection of type {targetType}.");
        }

        return Convert.ChangeType(plainText, targetType, CultureInfo.InvariantCulture);
    }
}
