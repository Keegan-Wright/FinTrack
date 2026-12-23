using System.Text;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
#if DEBUG
using FinanceTracker.Telemetry;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using TUnit.Assertions.Enums;
#endif

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

public class UserResultCacheTests : UnitTestBase, IDisposable
{
    private const string Name = "budget-spent.0196b3c4.2026-11";

    private static readonly Guid FirstUser = Guid.Parse("0196b3c4-7d2e-7a10-8f00-000000000001");
    private static readonly Guid SecondUser = Guid.Parse("0196b3c4-7d2e-7a10-8f00-000000000002");

    private readonly HybridCache _hybridCache = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider()
        .GetRequiredService<HybridCache>();

    private readonly UserDataVersions _versions = new(TimeProvider.System);

    private readonly FakeLogger<UserResultCache> _logger = new();

    private readonly TestMetrics _metrics = new();

    private readonly UserResultCache _subject;

    private int _created;

    public UserResultCacheTests() =>
        _subject = new UserResultCache(_hybridCache, _versions,
            new CacheEncryptionService(TestEncryptionKeys.Keyring()), _logger, _metrics.Metrics);

    [Test]
    public async Task GetOrCreate_Twice_WorksItOutOnce()
    {
        // Act
        CachedFigures first = await GetAsync(FirstUser, 10m);
        CachedFigures second = await GetAsync(FirstUser, 20m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_created).IsEqualTo(1);
            await Assert.That(first.Spent).IsEqualTo(10m);
            await Assert.That(second).IsEqualTo(first);
        }
    }

    [Test]
    public async Task GetOrCreate_SameNameForTwoUsers_KeepsThemApart()
    {
        // Act
        CachedFigures first = await GetAsync(FirstUser, 10m);
        CachedFigures second = await GetAsync(SecondUser, 20m);
        CachedFigures firstAgain = await GetAsync(FirstUser, 30m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_created).IsEqualTo(2);
            await Assert.That(second.Spent).IsEqualTo(20m);
            await Assert.That(firstAgain).IsEqualTo(first);
        }
    }

    [Test]
    public async Task GetOrCreate_AfterTheUsersDataChanged_WorksItOutAgain()
    {
        // Arrange
        await GetAsync(FirstUser, 10m);

        // Act
        _versions.Changed(FirstUser);
        CachedFigures after = await GetAsync(FirstUser, 20m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_created).IsEqualTo(2);
            await Assert.That(after.Spent).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task GetOrCreate_AfterAnotherUsersDataChanged_KeepsTheResult()
    {
        // Arrange
        await GetAsync(FirstUser, 10m);

        // Act
        _versions.Changed(SecondUser);
        CachedFigures after = await GetAsync(FirstUser, 20m);

        // Assert
        await Assert.That(after.Spent).IsEqualTo(10m);
    }

    [Test]
    public async Task GetOrCreate_AfterAHouseholdMembersDataChanged_WorksItOutAgain()
    {
        // Arrange, the result is worked out from the second user's data too
        await GetAsync(FirstUser, 10m, [SecondUser]);

        // Act
        _versions.Changed(SecondUser);
        CachedFigures after = await GetAsync(FirstUser, 20m, [SecondUser]);

        // Assert
        await Assert.That(after.Spent).IsEqualTo(20m);
    }

    [Test]
    public async Task GetOrCreate_KeepsTheEntryEncrypted()
    {
        // Arrange
        await GetAsync(FirstUser, 4321.98m);
        string key = $"fintrack:result:{FirstUser:N}:{Name}:{_versions.StampFor([FirstUser])}";

        // Act, the entry as the cache holds it
        byte[] stored = await _hybridCache.GetOrCreateAsync(key,
            static _ => ValueTask.FromException<byte[]>(new InvalidOperationException("Not cached")),
            cancellationToken: CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(stored.AsSpan().IndexOf("4321.98"u8)).IsEqualTo(-1);
            await Assert.That(stored.AsSpan().IndexOf("A label"u8)).IsEqualTo(-1);
        }
    }

    [Test]
    public async Task GetOrCreate_EntryThatWontDecrypt_WorksItOutAgain()
    {
        // Arrange, something under the key that wasn't encrypted for it
        string key = $"fintrack:result:{FirstUser:N}:{Name}:{_versions.StampFor([FirstUser])}";

        await _hybridCache.SetAsync(key, Encoding.UTF8.GetBytes("not an entry, long enough to be read as one"),
            cancellationToken: CancellationToken);

        // Act
        CachedFigures result = await GetAsync(FirstUser, 10m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_created).IsEqualTo(1);
            await Assert.That(result.Spent).IsEqualTo(10m);
            await Assert.That(_logger.LatestRecord.Level).IsEqualTo(LogLevel.Warning);
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("budget:spent")]
    [Arguments("budget spent")]
    public async Task GetOrCreate_NameWithOtherCharacters_Throws(string name)
    {
        // Act and Assert
        await Assert.That(async () => await _subject.GetOrCreateAsync(FirstUser, [], name,
                CachedFiguresJsonContext.Default.CachedFigures, Create(10m), CancellationToken))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task GetOrCreate_NoUser_Throws()
    {
        // Act and Assert
        await Assert.That(async () => await _subject.GetOrCreateAsync(Guid.Empty, [], Name,
                CachedFiguresJsonContext.Default.CachedFigures, Create(10m), CancellationToken))
            .Throws<ArgumentException>();
    }

    /// <summary>
    /// The cached result for <paramref name="userId"/>, worked out as <paramref name="spent"/> when it isn't cached.
    /// </summary>

#if DEBUG
    // The counter is only there in debug builds, for runs through Aspire
    [Test]
    public async Task GetOrCreate_CountsAMissThenAHitByKind()
    {
        // Arrange
        using MetricCollector<long> lookups = _metrics.Collect<long>(FinTrackMetrics.CacheLookupsName);

        // Act
        await GetAsync(FirstUser, 10m);
        await GetAsync(FirstUser, 10m);

        // Assert
        List<string> outcomes = lookups.GetMeasurementSnapshot()
            .Select(static x => x.Tags[TelemetryTags.Outcome]?.ToString() ?? string.Empty)
            .ToList();

        using (Assert.Multiple())
        {
            await Assert.That(outcomes).IsEquivalentTo(["miss", "hit"], CollectionOrdering.Matching);

            await Assert.That(lookups.GetMeasurementSnapshot().All(static x =>
                Equals(x.Tags[TelemetryTags.CacheKind], "budget-spent"))).IsTrue();
        }
    }
#endif

    public void Dispose()
    {
        _metrics.Dispose();
        GC.SuppressFinalize(this);
    }

    private ValueTask<CachedFigures> GetAsync(Guid userId, decimal spent, Guid[]? dataOwners = null) =>
        _subject.GetOrCreateAsync(userId, dataOwners ?? [], Name, CachedFiguresJsonContext.Default.CachedFigures,
            Create(spent), CancellationToken);

    /// <summary>
    /// Works out a result of <paramref name="spent"/>, counting each time it runs.
    /// </summary>
    private Func<CancellationToken, ValueTask<CachedFigures>> Create(decimal spent) => _ =>
    {
        _created++;

        return ValueTask.FromResult(new CachedFigures(spent, "A label"));
    };
}
