using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Extensions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Unit.FinanceTracker.Extensions;

public class OpenBankingExtensionsTests
{
    [Test]
    [Arguments(0, 15)]
    [Arguments(1, 30)]
    [Arguments(2, 45)]
    public async Task TooManyRequestsDelay_WaitsLongerEachRetry(int attemptNumber, int expectedSeconds) =>
        await Assert.That(OpenBankingExtensions.TooManyRequestsDelay(HttpStatusCode.TooManyRequests, attemptNumber))
            .IsEqualTo(TimeSpan.FromSeconds(expectedSeconds));

    [Test]
    [Arguments(HttpStatusCode.InternalServerError)]
    [Arguments(HttpStatusCode.ServiceUnavailable)]
    [Arguments(null)]
    public async Task TooManyRequestsDelay_OtherFailures_KeepTheStandardDelay(HttpStatusCode? statusCode) =>
        await Assert.That(OpenBankingExtensions.TooManyRequestsDelay(statusCode, 0)).IsNull();

    [Test]
    public async Task CreateDataRateLimiter_KeepsToTheConcurrentCallLimit()
    {
        // Arrange
        using RateLimiter limiter = OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 2, MaxCallsPerSecond = 100 })!;

        // Act
        using RateLimitLease first = limiter.AttemptAcquire();
        using RateLimitLease second = limiter.AttemptAcquire();
        using RateLimitLease third = limiter.AttemptAcquire();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first.IsAcquired).IsTrue();
            await Assert.That(second.IsAcquired).IsTrue();
            await Assert.That(third.IsAcquired).IsFalse();
        }
    }

    [Test]
    public async Task CreateDataRateLimiter_FinishedCallFreesItsSlot()
    {
        // Arrange
        using RateLimiter limiter = OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 1, MaxCallsPerSecond = 100 })!;
        limiter.AttemptAcquire().Dispose();

        // Act
        using RateLimitLease next = limiter.AttemptAcquire();

        // Assert
        await Assert.That(next.IsAcquired).IsTrue();
    }

    [Test]
    public async Task CreateDataRateLimiter_KeepsToTheCallsPerSecondLimit()
    {
        // Arrange
        using RateLimiter limiter = OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 100, MaxCallsPerSecond = 2 })!;

        // Act, each call finishes straight away so only the per second limit applies
        limiter.AttemptAcquire().Dispose();
        limiter.AttemptAcquire().Dispose();
        using RateLimitLease third = limiter.AttemptAcquire();

        // Assert
        await Assert.That(third.IsAcquired).IsFalse();
    }

    [Test]
    [Arguments(-1, 4)]
    [Arguments(2, -1)]
    public async Task CreateDataRateLimiter_NegativeLimit_Throws(int maxConcurrentCalls, int maxCallsPerSecond) =>
        await Assert.That(() => OpenBankingExtensions.CreateDataRateLimiter(new TrueLayerThrottlingOptions
        {
            MaxConcurrentCalls = maxConcurrentCalls,
            MaxCallsPerSecond = maxCallsPerSecond
        })).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task CreateDataRateLimiter_NoConcurrentCallLimit_KeepsToTheCallsPerSecondLimit()
    {
        // Arrange
        using RateLimiter limiter = OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 0, MaxCallsPerSecond = 2 })!;

        // Act, each lease is held so only a concurrent call limit would refuse the second
        using RateLimitLease first = limiter.AttemptAcquire();
        using RateLimitLease second = limiter.AttemptAcquire();
        using RateLimitLease third = limiter.AttemptAcquire();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(second.IsAcquired).IsTrue();
            await Assert.That(third.IsAcquired).IsFalse();
        }
    }

    [Test]
    public async Task CreateDataRateLimiter_NoCallsPerSecondLimit_KeepsToTheConcurrentCallLimit()
    {
        // Arrange
        using RateLimiter limiter = OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 1, MaxCallsPerSecond = 0 })!;

        // Act, each call finishes straight away so only a per second limit would refuse them
        limiter.AttemptAcquire().Dispose();
        limiter.AttemptAcquire().Dispose();
        using RateLimitLease held = limiter.AttemptAcquire();
        using RateLimitLease overLimit = limiter.AttemptAcquire();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(held.IsAcquired).IsTrue();
            await Assert.That(overLimit.IsAcquired).IsFalse();
        }
    }

    [Test]
    public async Task CreateDataRateLimiter_NoLimits_ThrottlesNothing() =>
        await Assert.That(OpenBankingExtensions.CreateDataRateLimiter(
            new TrueLayerThrottlingOptions { MaxConcurrentCalls = 0, MaxCallsPerSecond = 0 })).IsNull();

    [Test]
    [Arguments(TrueLayerApiService.StandardHttpClientName)]
    [Arguments(TrueLayerApiService.DataHttpClientName)]
    [Arguments(EnableBankingApiService.HttpClientName)]
    public async Task AddOpenBanking_EveryClientWaitsLongerBeforeRetryingTooManyRequests(string clientName)
    {
        // Arrange
        StubTrueLayerHandler trueLayer =
            new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));
        await using ServiceProvider services = BuildServices(clientName, trueLayer);
        using HttpClient client = services.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);
        using CancellationTokenSource cancellation = new();

        // Act, the standard handler's own retry would come round within a few seconds
        Task<HttpResponseMessage> request = client.GetAsync(TrueLayerUrl, cancellation.Token);
        await WaitForCallsAsync(trueLayer, 1);
        await Task.Delay(TimeSpan.FromSeconds(3));
        int callsBeforeTheWaitEnds = trueLayer.Calls;
        await cancellation.CancelAsync();

        // Assert
        await Assert.That(callsBeforeTheWaitEnds).IsEqualTo(1);
        await Assert.That(async () => await request).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task AddOpenBanking_DataClient_KeepsToTheConcurrentCallLimit()
    {
        // Arrange
        TaskCompletionSource<HttpResponseMessage> trueLayerAnswers = new();
        StubTrueLayerHandler trueLayer = new(_ => trueLayerAnswers.Task);
        await using ServiceProvider services =
            BuildServices(TrueLayerApiService.DataHttpClientName, trueLayer, maxConcurrentCalls: 2);
        using HttpClient client = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(TrueLayerApiService.DataHttpClientName);

        // Act
        Task<HttpResponseMessage>[] requests = [.. Enumerable.Range(0, 3).Select(_ => client.GetAsync(TrueLayerUrl))];
        await WaitForCallsAsync(trueLayer, 2);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        int callsInFlight = trueLayer.Calls;
        trueLayerAnswers.SetResult(new HttpResponseMessage(HttpStatusCode.OK));
        await Task.WhenAll(requests);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(callsInFlight).IsEqualTo(2);
            await Assert.That(trueLayer.Calls).IsEqualTo(3);
        }
    }

    [Test]
    public async Task AddOpenBanking_StandardClient_IsntThrottled()
    {
        // Arrange, a limit is set so it would hold the third call up if it applied
        TaskCompletionSource<HttpResponseMessage> trueLayerAnswers = new();
        StubTrueLayerHandler trueLayer = new(_ => trueLayerAnswers.Task);
        await using ServiceProvider services =
            BuildServices(TrueLayerApiService.StandardHttpClientName, trueLayer, maxConcurrentCalls: 2);
        using HttpClient client = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(TrueLayerApiService.StandardHttpClientName);

        // Act
        Task<HttpResponseMessage>[] requests = [.. Enumerable.Range(0, 3).Select(_ => client.GetAsync(TrueLayerUrl))];
        await WaitForCallsAsync(trueLayer, 3);
        trueLayerAnswers.SetResult(new HttpResponseMessage(HttpStatusCode.OK));
        await Task.WhenAll(requests);

        // Assert
        await Assert.That(trueLayer.Calls).IsEqualTo(3);
    }

    [Test]
    public async Task ReadEnableBankingConfiguration_AllSet_IsConfiguredWithTheKeyFromItsFile()
    {
        // Arrange
        string keyPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(keyPath, "-----BEGIN PRIVATE KEY-----");
            IConfiguration configuration = Configuration(new Dictionary<string, string?>
            {
                [FinTrackEnvironment.EnableBankingApplicationId] = "application",
                [FinTrackEnvironment.EnableBankingPrivateKeyPath] = keyPath,
                [FinTrackEnvironment.EnableBankingAuthRedirectUrl] = "https://localhost/callback",
                [FinTrackEnvironment.EnableBankingCountries] = "fi, se,,"
            });

            // Act
            EnableBankingConfiguration enableBanking =
                OpenBankingExtensions.ReadEnableBankingConfiguration(configuration);

            // Assert
            using (Assert.Multiple())
            {
                await Assert.That(enableBanking.IsConfigured).IsTrue();
                await Assert.That(enableBanking.PrivateKeyPem).IsEqualTo("-----BEGIN PRIVATE KEY-----");
                await Assert.That(enableBanking.Countries).IsEquivalentTo(["FI", "SE"]);
                await Assert.That(enableBanking.BaseUrl).IsEqualTo(EnableBankingConfiguration.DefaultBaseUrl);
            }
        }
        finally
        {
            File.Delete(keyPath);
        }
    }

    [Test]
    public async Task ReadEnableBankingConfiguration_NothingSet_IsntConfigured()
    {
        // Act
        EnableBankingConfiguration enableBanking =
            OpenBankingExtensions.ReadEnableBankingConfiguration(Configuration([]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(enableBanking.IsConfigured).IsFalse();
            await Assert.That(enableBanking.Countries).IsEmpty();
        }
    }

    [Test]
    public async Task ReadEnableBankingConfiguration_NoRedirectSet_ComesBackToTheBankConnectionsPage()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.PublicUrl] = "https://fintrack.example.com/money"
        });

        // Act
        EnableBankingConfiguration enableBanking = OpenBankingExtensions.ReadEnableBankingConfiguration(configuration);

        // Assert
        await Assert.That(enableBanking.AuthRedirectUrl)
            .IsEqualTo(new Uri("https://fintrack.example.com/money/ProviderSetup"));
    }

    [Test]
    public async Task ReadEnableBankingConfiguration_RedirectSet_IsUsedOverTheAppsAddress()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.PublicUrl] = "https://fintrack.example.com",
            [FinTrackEnvironment.EnableBankingAuthRedirectUrl] = "https://elsewhere.example.com/back"
        });

        // Act
        EnableBankingConfiguration enableBanking = OpenBankingExtensions.ReadEnableBankingConfiguration(configuration);

        // Assert
        await Assert.That(enableBanking.AuthRedirectUrl).IsEqualTo(new Uri("https://elsewhere.example.com/back"));
    }

    [Test]
    public async Task ReadPlaidConfiguration_OnlyTheCredentials_UsesTheSandboxTheUsAndCanadaAndTheAppsPage()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.PlaidClientId] = "client",
            [FinTrackEnvironment.PlaidSecret] = "secret",
            [FinTrackEnvironment.PublicUrl] = "https://fintrack.example.com"
        });

        // Act
        PlaidConfiguration plaid = OpenBankingExtensions.ReadPlaidConfiguration(configuration);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plaid.IsConfigured).IsTrue();
            await Assert.That(plaid.BaseUrl).IsEqualTo(PlaidConfiguration.SandboxBaseUrl);
            await Assert.That(plaid.Countries).IsEquivalentTo(["US", "CA"]);
            await Assert.That(plaid.AuthRedirectUrl)
                .IsEqualTo(new Uri("https://fintrack.example.com/ProviderSetup"));
        }
    }

    [Test]
    public async Task ReadPlaidConfiguration_ProductionAndCountries_AreUsed()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.PlaidEnvironment] = "Production",
            [FinTrackEnvironment.PlaidCountries] = "us, gb,,"
        });

        // Act
        PlaidConfiguration plaid = OpenBankingExtensions.ReadPlaidConfiguration(configuration);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plaid.IsConfigured).IsFalse();
            await Assert.That(plaid.BaseUrl).IsEqualTo(PlaidConfiguration.ProductionBaseUrl);
            await Assert.That(plaid.Countries).IsEquivalentTo(["US", "GB"]);
        }
    }

    [Test]
    public async Task ReadPlaidConfiguration_AnotherEnvironment_Throws()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.PlaidEnvironment] = "development"
        });

        // Act & Assert
        await Assert.That(() => OpenBankingExtensions.ReadPlaidConfiguration(configuration))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ReadEnableBankingConfiguration_KeyFileMissing_Throws()
    {
        // Arrange
        IConfiguration configuration = Configuration(new Dictionary<string, string?>
        {
            [FinTrackEnvironment.EnableBankingPrivateKeyPath] =
                Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}", "missing.pem")
        });

        // Act & Assert
        await Assert.That(() => OpenBankingExtensions.ReadEnableBankingConfiguration(configuration))
            .Throws<InvalidOperationException>();
    }

    private static readonly Uri TrueLayerUrl = new("https://truelayer.test/data/v1/me");

    /// <summary>
    /// The app's HTTP clients as it registers them, the service defaults then open banking, with
    /// <paramref name="trueLayer"/> answering <paramref name="clientName"/>'s requests.
    /// </summary>
    /// <param name="maxConcurrentCalls">Configured rather than left to the default, which is no limit.</param>
    private static ServiceProvider BuildServices(string clientName, StubTrueLayerHandler trueLayer,
        int? maxConcurrentCalls = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        if (maxConcurrentCalls is not null)
        {
            builder.Configuration[$"{TrueLayerThrottlingOptions.SectionName}:" +
                                  $"{nameof(TrueLayerThrottlingOptions.MaxConcurrentCalls)}"] =
                maxConcurrentCalls.Value.ToString(CultureInfo.InvariantCulture);
        }

        builder.AddServiceDefaults();
        builder.AddOpenBanking();
        builder.Services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => trueLayer);

        return builder.Services.BuildServiceProvider();
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static async Task WaitForCallsAsync(StubTrueLayerHandler trueLayer, int calls)
    {
        using CancellationTokenSource timeout = new(TestTimeouts.Wait);

        while (trueLayer.Calls < calls)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }
}
