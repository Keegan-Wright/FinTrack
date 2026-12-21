using System.Globalization;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// The keyring for column encryption. Every key stays readable, new values are written with
/// <see cref="CurrentKeyId"/>. Rotating is adding a key, pointing <see cref="CurrentKeyId"/> at it and restarting,
/// startup re-encrypts anything still under an older key.
/// </summary>
public sealed class EncryptionConfiguration
{
    /// <summary>
    /// Key length in bytes, AES-256.
    /// </summary>
    public const int KeySize = 32;

    /// <summary>
    /// Every key, by id.
    /// </summary>
    public required IReadOnlyDictionary<int, byte[]> Keys { get; init; }

    /// <summary>
    /// The key new values are encrypted with.
    /// </summary>
    public required int CurrentKeyId { get; init; }

    /// <summary>
    /// Reads keys written as <c>id:base64key</c> pairs separated by <c>;</c>, e.g. <c>1:AbC...=;2:XyZ...=</c>.
    /// </summary>
    /// <param name="keys">The keys, as written.</param>
    /// <param name="currentKeyId">The key new values are encrypted with.</param>
    /// <exception cref="FormatException">The keys aren't in that format.</exception>
    public static EncryptionConfiguration Parse(string keys, int currentKeyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keys);

        Dictionary<int, byte[]> keyring = [];

        foreach (string entry in keys.Split(';',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = entry.Split(':', 2);

            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                throw new FormatException("Encryption keys must be written as id:base64key pairs separated by ';'.");
            }

            if (!keyring.TryAdd(id, Convert.FromBase64String(parts[1])))
            {
                throw new FormatException($"Encryption key {id} is listed more than once.");
            }
        }

        return new EncryptionConfiguration { Keys = keyring, CurrentKeyId = currentKeyId };
    }

    /// <summary>
    /// The keys written as <see cref="Parse"/> reads them, <c>id:base64key</c> pairs separated by <c>;</c>, e.g. for a
    /// backup to hold. A string can't be wiped, so keep it no longer than needed.
    /// </summary>
    public string Format() => string.Join(';', Keys.OrderBy(static x => x.Key).Select(static x =>
        string.Create(CultureInfo.InvariantCulture, $"{x.Key}:{Convert.ToBase64String(x.Value)}")));

    /// <summary>
    /// A new random key, base64 encoded, for adding to the keyring.
    /// </summary>
    public static string GenerateKey() =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(KeySize));
}
