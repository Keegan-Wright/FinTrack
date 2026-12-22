using System.Text.Json.Serialization.Metadata;

namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// Keeps results worked out from a user's data in memory, encrypted, until the data changes or a short time passes.
/// The only way results are cached, so every entry is keyed on its user and the data it came from.
/// </summary>
public interface IUserResultCache
{
    /// <summary>
    /// The result named <paramref name="name"/> for <paramref name="userId"/>, from the cache when the data it came
    /// from hasn't changed since, otherwise from <paramref name="create"/>.
    /// </summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="userId">Who the result is for. Always part of the key.</param>
    /// <param name="dataOwners">Other users whose data the result is worked out from, e.g. household members.</param>
    /// <param name="name">What the result is and anything it depends on beyond the data, e.g. budget id and month.
    /// Letters, digits, dashes and dots.</param>
    /// <param name="typeInfo">How to write the result, source generated.</param>
    /// <param name="create">Works the result out when it isn't cached.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    ValueTask<T> GetOrCreateAsync<T>(Guid userId, IEnumerable<Guid> dataOwners, string name,
        JsonTypeInfo<T> typeInfo, Func<CancellationToken, ValueTask<T>> create, CancellationToken cancellationToken);
}
