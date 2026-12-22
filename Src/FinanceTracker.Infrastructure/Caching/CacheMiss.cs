using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FinanceTracker.Infrastructure.Common.Encryption;

namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// Works a result out when it isn't cached, and keeps it, so the caller has it without decrypting the entry again.
/// </summary>
/// <typeparam name="T">The result.</typeparam>
/// <param name="key">The entry's key.</param>
/// <param name="typeInfo">How to write the result.</param>
/// <param name="create">Works the result out.</param>
/// <param name="encryption">Encrypts the entry.</param>
internal sealed class CacheMiss<T>(
    string key,
    JsonTypeInfo<T> typeInfo,
    Func<CancellationToken, ValueTask<T>> create,
    ICacheEncryptionService encryption)
{
    /// <summary>
    /// The result, once worked out.
    /// </summary>
    public T? Created { get; private set; }

    /// <summary>
    /// Whether this call worked the result out, rather than it coming from the cache.
    /// </summary>
    public bool HasCreated { get; private set; }

    /// <summary>
    /// Works the result out and encrypts it for the cache.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async ValueTask<byte[]> CreateAsync(CancellationToken cancellationToken)
    {
        T result = await create(cancellationToken);
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(result, typeInfo);

        try
        {
            byte[] stored = encryption.Encrypt(content, key);
            Created = result;
            HasCreated = true;

            return stored;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }
}
