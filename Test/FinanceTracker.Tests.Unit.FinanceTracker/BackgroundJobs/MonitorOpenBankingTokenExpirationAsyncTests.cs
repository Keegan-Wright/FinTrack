using FinanceTracker.BackgroundJobs;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Telemetry;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.FinanceTracker.BackgroundJobs;

public class MonitorOpenBankingTokenExpirationAsyncTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";


    [Test]
    public async Task Execute_ConsentLapsed_RevokesActiveToken()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank"))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", Lapsed()));

        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject();
        DateTime before = DateTime.UtcNow;

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync("bank");

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.ActiveToken).IsNull();
            await Assert.That(connection.Syncing.AccessTokens.Single().RevokedAt!.Value).IsGreaterThanOrEqualTo(before);
        }
    }

    [Test]
    public async Task Execute_ConsentStillValid_KeepsActiveToken()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank"))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", DateTime.UtcNow.AddHours(1)));

        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject();

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync("bank");
        await Assert.That(connection.Syncing.ActiveToken).IsNotNull();
    }

    [Test]
    public async Task Execute_ConsentLapsedButAlreadyRevoked_LeavesRevocationUnchanged()
    {
        // Arrange
        DateTime revokedAt = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank", revokedAt.AddDays(-1)))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", Lapsed()))
            .Do(s => s.BankConnectionScenario.WithRevokedToken("bank", revokedAt));

        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject();

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync("bank");
        await Assert.That(connection.Syncing.AccessTokens.Single().RevokedAt).IsEqualTo(revokedAt);
    }

    [Test]
    public async Task Execute_OnlyRevokesLapsedConnectionsAcrossUsers()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("lapsed", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("lapsed"))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("lapsed", Lapsed()))
            .Do(s => s.BankConnectionScenario.WithConnection("valid", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("valid"))
            .Do(s => s.BankConnectionScenario.WithConnection("their-lapsed", OtherUsername))
            .Do(s => s.BankConnectionScenario.WithAccessToken("their-lapsed"))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("their-lapsed", Lapsed()));

        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject();

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((await LoadConnectionAsync("lapsed")).Syncing.ActiveToken).IsNull();
            await Assert.That((await LoadConnectionAsync("their-lapsed")).Syncing.ActiveToken).IsNull();
            await Assert.That((await LoadConnectionAsync("valid")).Syncing.ActiveToken).IsNotNull();
        }
    }

    [Test]
    public async Task Execute_ConsentLapsed_KeepsConnectionAndTokenHistory()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank", DateTime.UtcNow.AddDays(-100)))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank"))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", Lapsed()));

        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject();

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync("bank");

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.AccessTokens.Count).IsEqualTo(2);
            await Assert.That(connection.Syncing.AccessTokens.All(x => x.IsRevoked)).IsTrue();
        }
    }

    [Test]
    public async Task Execute_RecordsConnectionsByStateAndHowLongAgoTheOldestSynced()
    {
        // Arrange
        DateTime now = DateTime.UtcNow;

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("ok", Username))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("ok", now.AddDays(60)))
            .Do(s => s.BankConnectionScenario.WithConnection("due", Username))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("due", now.AddDays(7)))
            .Do(s => s.BankConnectionScenario.WithConnection("lapsed", Username))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("lapsed", Lapsed()))
            .Do(s => s.BankConnectionScenario.WithConnection("failing", Username))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("failing", now.AddDays(60)))
            .Do(s => s.BankConnectionScenario.WithSyncFailing("failing", now.AddDays(-2)))
            .Do(s => s.BankAccountScenario.WithAccount("ok-account", "ok"))
            .Do(s => s.BankAccountScenario.WithSyncLog("ok-account", SyncType.Account, now.AddHours(-3)))
            .Do(s => s.BankAccountScenario.WithAccount("failing-account", "failing"))
            .Do(s => s.BankAccountScenario.WithSyncLog("failing-account", SyncType.Account, now.AddDays(-2)))
            .Do(s => s.BankAccountScenario.WithAccount("lapsed-account", "lapsed"))
            .Do(s => s.BankAccountScenario.WithSyncLog("lapsed-account", SyncType.Account, now.AddDays(-30)));

        using TestMetrics metrics = new(new FixedTimeProvider(now));
        using MetricCollector<long> connections = metrics.Collect<long>(FinTrackMetrics.ConnectionsName);
        using MetricCollector<double> oldestAge = metrics.Collect<double>(FinTrackMetrics.OldestSyncAgeName);

        // Act
        await BuildSubject([], metrics.Metrics).Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert
        Dictionary<string, long> byState = connections.GetMeasurementSnapshot()
            .ToDictionary(static x => x.Tags[TelemetryTags.ConnectionState]!.ToString()!, static x => x.Value);

        oldestAge.RecordObservableInstruments();

        using (Assert.Multiple())
        {
            await Assert.That(byState).IsEquivalentTo(new Dictionary<string, long>
            {
                ["ok"] = 1, ["renewal_due"] = 1, ["lapsed"] = 1, ["failing"] = 1
            });

            // The failing connection's, the lapsed one can't sync so isn't waiting
            await Assert.That(oldestAge.LastMeasurement!.Value).IsEqualTo(TimeSpan.FromDays(2).TotalSeconds);
        }
    }

    private static DateTime Lapsed() => DateTime.UtcNow.AddHours(-1);

    private async Task<BankConnection> LoadConnectionAsync(string connectionName)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.ConnectionMappings[connectionName];

        return await context.BankConnections.Include(x => x.Authorisations).ThenInclude(x => x.AccessTokens)
            .SingleAsync(x => x.Id == id, CancellationToken);
    }

    [Test]
    public async Task Execute_ConsentEndingWithinAWeek_RaisesTheOwnersNoticesOnly()
    {
        // Arrange, one owner's ends in 3 days, another's in a month
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", DateTime.UtcNow.AddDays(3)))
            .Do(s => s.BankConnectionScenario.WithConnection("other", OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConsentExpiresAt("other", DateTime.UtcNow.AddDays(30)));

        List<Guid> notified = [];
        MonitorOpenBankingTokenExpirationAsync subject = BuildSubject(notified);

        // Act
        await subject.Execute(JobContexts.Scheduled(), CancellationToken);

        // Assert, acting as that owner
        await Assert.That(notified).IsEquivalentTo([Scenario.UserMappings[Username]]);
    }

    private MonitorOpenBankingTokenExpirationAsync BuildSubject() => BuildSubject([]);

    /// <param name="notified">Who the consent notices were raised as, in turn.</param>
    /// <param name="metrics">Where the connections' states go, nowhere watched unless given.</param>
    private MonitorOpenBankingTokenExpirationAsync BuildSubject(List<Guid> notified, FinTrackMetrics? metrics = null)
    {
        ServiceCollection services = new();
        services.AddCurrentUser();

        services.AddScoped<IConsentNotices>(provider =>
        {
            IConsentNotices notices = Substitute.For<IConsentNotices>();
            ICurrentUser user = provider.GetRequiredService<ICurrentUser>();
            notices.NotifyAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            {
                notified.Add(user.UserId);
                return Task.CompletedTask;
            });
            return notices;
        });

        return new MonitorOpenBankingTokenExpirationAsync(DbContextFactory,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), TimeProvider.System,
            NullLogger<MonitorOpenBankingTokenExpirationAsync>.Instance, metrics ?? TestMetrics.Unobserved);
    }
}
