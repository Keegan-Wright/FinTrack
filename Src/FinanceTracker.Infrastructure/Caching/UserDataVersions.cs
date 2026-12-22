using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Caching;

/// <inheritdoc cref="IUserDataVersions"/>
/// <remarks>
/// Kept in memory, as the cache is. Both start again on a restart.
/// <para>
/// Every change takes a new number from one counter, so a number is never reused. A user whose last change is older
/// than <see cref="SettledAfter"/> is forgotten, as every result cached before that change has expired by then. Their
/// stamp goes back to nothing, which only misses the results cached since, as no later change can reach the same
/// number again. Forgetting a user any sooner, or restarting their count, could bring a stale result back.
/// </para>
/// </remarks>
/// <param name="timeProvider">The clock.</param>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IUserDataVersions>]
public sealed class UserDataVersions(TimeProvider timeProvider) : IUserDataVersions
{
    /// <summary>
    /// How long after their last change a user is forgotten. A minute past the cache's lifetime, so a clock edge
    /// can't catch an entry that hasn't quite expired.
    /// </summary>
    public static readonly TimeSpan SettledAfter = UserResultCache.Lifetime + TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<Guid, UserDataVersion> _versions = new();

    private long _lastNumber;

    private long _everyone;

    private long _lastSweepTicks;

    /// <summary>
    /// How many users are remembered, for tests.
    /// </summary>
    internal int Remembered => _versions.Count;

    /// <inheritdoc/>
    public string StampFor(IEnumerable<Guid> owners)
    {
        ArgumentNullException.ThrowIfNull(owners);

        StringBuilder stamp = new();
        stamp.Append(CultureInfo.InvariantCulture, $"e{Interlocked.Read(ref _everyone)}");

        foreach (Guid owner in owners.Distinct().Order())
        {
            long number = _versions.TryGetValue(owner, out UserDataVersion version) ? version.Number : 0;
            stamp.Append(CultureInfo.InvariantCulture, $".{owner:N}-{number}");
        }

        return stamp.ToString();
    }

    /// <inheritdoc/>
    public void Changed(Guid userId)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        _versions[userId] = new UserDataVersion(Interlocked.Increment(ref _lastNumber), now);

        ForgetSettledUsers(now);
    }

    /// <inheritdoc/>
    public void ChangedForEveryone() => Interlocked.Increment(ref _everyone);

    /// <summary>
    /// Forgets users whose last change is older than <see cref="SettledAfter"/>, at most once in that time.
    /// </summary>
    /// <param name="now">The time of the change that called it.</param>
    private void ForgetSettledUsers(DateTimeOffset now)
    {
        long lastSweepTicks = Interlocked.Read(ref _lastSweepTicks);

        if (now.UtcTicks - lastSweepTicks < SettledAfter.Ticks)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _lastSweepTicks, now.UtcTicks, lastSweepTicks) != lastSweepTicks)
        {
            return;
        }

        foreach (KeyValuePair<Guid, UserDataVersion> entry in _versions)
        {
            if (now - entry.Value.ChangedAt >= SettledAfter)
            {
                // Only removed if unchanged since it was read, so a change made meanwhile is kept
                _versions.TryRemove(entry);
            }
        }
    }
}
