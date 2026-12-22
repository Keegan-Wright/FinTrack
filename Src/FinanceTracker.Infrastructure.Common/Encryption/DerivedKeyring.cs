using System.Security.Cryptography;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// The keyring's keys for one use, each derived from its keyring key with HKDF-SHA256, so no two uses ever share a
/// key and the keyring's own keys are never used directly. No salt, as RFC 5869 allows when the keyring key is already
/// uniformly random.
/// </summary>
internal sealed class DerivedKeyring
{
    private readonly Dictionary<int, byte[]> _keys;

    /// <param name="configuration">The keyring.</param>
    /// <param name="purpose">What the keys are for, e.g. <c>FinTrack file encryption v1</c>.</param>
    /// <exception cref="ArgumentException">The current key isn't in the keyring, or a key isn't
    /// <see cref="EncryptionConfiguration.KeySize"/> bytes.</exception>
    public DerivedKeyring(EncryptionConfiguration configuration, byte[] purpose)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (!configuration.Keys.ContainsKey(configuration.CurrentKeyId))
        {
            throw new ArgumentException(
                $"The current encryption key {configuration.CurrentKeyId} isn't in the keyring.",
                nameof(configuration));
        }

        _keys = [];

        foreach ((int id, byte[] key) in configuration.Keys)
        {
            if (key.Length != EncryptionConfiguration.KeySize)
            {
                throw new ArgumentException($"Encryption key {id} must be {EncryptionConfiguration.KeySize} bytes.",
                    nameof(configuration));
            }

            _keys[id] = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, EncryptionConfiguration.KeySize, salt: [],
                purpose);
        }

        CurrentKeyId = configuration.CurrentKeyId;
    }

    /// <summary>
    /// The key new values are written with.
    /// </summary>
    public int CurrentKeyId { get; }

    /// <summary>
    /// The derived key for <see cref="CurrentKeyId"/>.
    /// </summary>
    public byte[] Current => _keys[CurrentKeyId];

    /// <summary>
    /// The derived key for <paramref name="keyId"/>, null when it isn't in the keyring.
    /// </summary>
    /// <param name="keyId">The key's id.</param>
    public byte[]? Find(int keyId) => _keys.GetValueOrDefault(keyId);

    /// <summary>
    /// The derived key for <paramref name="keyId"/>, for reading something written under it.
    /// </summary>
    /// <param name="keyId">The key's id.</param>
    /// <param name="what">What was written, for the message, e.g. <c>value</c>.</param>
    /// <exception cref="CryptographicException">The key isn't in the keyring.</exception>
    public byte[] For(int keyId, string what) =>
        Find(keyId) ?? throw new CryptographicException(
            $"The {what} was encrypted with key {keyId}, which isn't in the keyring.");
}
