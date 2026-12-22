using System.Buffers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Telemetry;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Caching;

/// <inheritdoc cref="IUserResultCache"/>
/// <remarks>
/// Entries live in this process's memory only, never a distributed cache, and are encrypted for their key, so a
/// memory dump shows ciphertext and an entry read under any other key fails to decrypt. They expire after
/// <see cref="Lifetime"/>, and a change to the data moves its version on, which leaves them unreachable.
/// </remarks>
/// <param name="cache">The app's cache.</param>
/// <param name="versions">The users' data versions.</param>
/// <param name="encryption">Encrypts the entries.</param>
/// <param name="logger">Logs entries that won't decrypt.</param>
/// <param name="metrics">Counts what the cache had and didn't, in debug builds.</param>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IUserResultCache>]
public sealed class UserResultCache(
    HybridCache cache,
    IUserDataVersions versions,
    ICacheEncryptionService encryption,
    ILogger<UserResultCache> logger,
    FinTrackMetrics metrics) : IUserResultCache
{
    /// <summary>
    /// How long an entry is kept, whether or not it's read.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(20);

    private const string KeyPrefix = "fintrack:result";

    private static readonly SearchValues<char> NameCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-.");

    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        Expiration = Lifetime,
        LocalCacheExpiration = Lifetime,
        Flags = HybridCacheEntryFlags.DisableDistributedCache
    };

    /// <inheritdoc/>
    public async ValueTask<T> GetOrCreateAsync<T>(Guid userId, IEnumerable<Guid> dataOwners, string name,
        JsonTypeInfo<T> typeInfo, Func<CancellationToken, ValueTask<T>> create, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataOwners);
        ArgumentNullException.ThrowIfNull(typeInfo);
        ArgumentNullException.ThrowIfNull(create);

        string key = KeyFor(userId, dataOwners, name);
        CacheMiss<T> miss = new(key, typeInfo, create, encryption);

        byte[] stored = await cache.GetOrCreateAsync(key, miss, static (state, token) => state.CreateAsync(token),
            EntryOptions, cancellationToken: cancellationToken);

        metrics.CacheLookedUp(KindOf(name), hit: !miss.HasCreated);

        if (miss.HasCreated)
        {
            return miss.Created!;
        }

        try
        {
            return Read(stored, key, typeInfo);
        }
        catch (CryptographicException exception)
        {
            // Not expected, the key is in the authenticated data. Worked out again, never trusted
            logger.LogCachedResultUnreadable(exception, name, userId);
            await cache.RemoveAsync(key, cancellationToken);

            return await create(cancellationToken);
        }
    }

    /// <summary>
    /// What kind of result <paramref name="name"/> is, the part before its first dot, for the metrics.
    /// </summary>
    /// <param name="name">The result's name.</param>
    private static string KindOf(string name)
    {
        int dot = name.IndexOf('.', StringComparison.Ordinal);

        if (dot < 0)
        {
            return name;
        }

        return name[..dot];
    }

    /// <summary>
    /// The entry's key, the user's id first, then the name and the data versions it was worked out from.
    /// </summary>
    /// <param name="userId">Who the result is for.</param>
    /// <param name="dataOwners">Other users whose data it comes from.</param>
    /// <param name="name">What the result is.</param>
    private string KeyFor(Guid userId, IEnumerable<Guid> dataOwners, string name)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A cached result needs its user.", nameof(userId));
        }

        if (string.IsNullOrEmpty(name) || name.AsSpan().ContainsAnyExcept(NameCharacters))
        {
            throw new ArgumentException("A cached result's name is letters, digits, dashes and dots.", nameof(name));
        }

        string stamp = versions.StampFor(dataOwners.Append(userId));

        return $"{KeyPrefix}:{userId:N}:{name}:{stamp}";
    }

    /// <summary>
    /// Decrypts and reads an entry.
    /// </summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="stored">The entry.</param>
    /// <param name="key">Its key.</param>
    /// <param name="typeInfo">How to read it.</param>
    private T Read<T>(byte[] stored, string key, JsonTypeInfo<T> typeInfo)
    {
        byte[] content = encryption.Decrypt(stored, key);

        try
        {
            return JsonSerializer.Deserialize(content, typeInfo)!;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }
}
