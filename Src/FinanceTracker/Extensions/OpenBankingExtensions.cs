using System.Diagnostics;
using System.Net;
using System.Threading.RateLimiting;
using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;
using FinanceTracker.Infrastructure.OpenBanking.Plaid;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer;
using FinanceTracker.Telemetry;
using Microsoft.Extensions.Http.Resilience;

namespace FinanceTracker.Extensions;

/// <summary>
/// Registers the bank aggregators' settings and the HTTP clients they're called through, TrueLayer's two that
/// <see cref="TrueLayerApiService"/> uses, Enable Banking's one that <see cref="EnableBankingApiService"/> uses and
/// Plaid's one that <see cref="PlaidApiService"/> uses.
/// Either aggregator's settings can be left out, it isn't offered then.
/// </summary>
/// <remarks>
/// Every HTTP client gets the standard resilience handler from the service defaults. Its options and pipeline go by
/// one name shared across every client, so these clients swap it for their own, tuned for TrueLayer, whose rate limiter
/// refuses bursts with a 429 and no <c>Retry-After</c>. Enable Banking's documents no <c>Retry-After</c> either.
/// <list type="bullet">
/// <item>Every one waits longer before retrying a 429, see <see cref="TooManyRequestsDelay"/>.</item>
/// <item>The data client, which a sync calls, is throttled by <see cref="CreateDataRateLimiter"/>. The standard client,
/// for sign-ins and logos, isn't, so a running sync doesn't hold them up.</item>
/// </list>
/// </remarks>
public static class OpenBankingExtensions
{
    /// <summary>
    /// The Bank connections page, which finishes connecting a bank when the aggregator sends the user back to it.
    /// </summary>
    private const string BankConnectionsPath = "ProviderSetup";

    /// <summary>
    /// The gap between retries of a 429, each retry waits one more step than the last.
    /// </summary>
    private static readonly TimeSpan TooManyRequestsBackOffStep = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Long enough for every 429 retry's wait, 15 + 30 + 45 seconds, plus the attempts themselves.
    /// </summary>
    private static readonly TimeSpan TotalRequestTimeout = TimeSpan.FromMinutes(2);

    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Enable Banking's and Plaid's settings and HTTP clients, and TrueLayer's settings and its two HTTP clients,
        /// <see cref="TrueLayerApiService.StandardHttpClientName"/> and the throttled
        /// <see cref="TrueLayerApiService.DataHttpClientName"/>, limited by
        /// <see cref="TrueLayerThrottlingOptions"/> from <see cref="TrueLayerThrottlingOptions.SectionName"/>.
        /// </summary>
        public WebApplicationBuilder AddOpenBanking()
        {
            builder.Services.AddSingleton(ReadTrueLayerConfiguration(builder.Configuration));
            builder.Services.AddSingleton(ReadEnableBankingConfiguration(builder.Configuration));
            builder.Services.AddSingleton(ReadPlaidConfiguration(builder.Configuration));

            TrueLayerThrottlingOptions throttling =
                builder.Configuration.GetSection(TrueLayerThrottlingOptions.SectionName)
                    .Get<TrueLayerThrottlingOptions>() ?? new TrueLayerThrottlingOptions();

            // One limiter for the whole integration, every user's connections share TrueLayer's limit on the client id.
            // Built at startup for up front errors.
            RateLimiter? dataRateLimiter = CreateDataRateLimiter(throttling);

            AddAggregatorClient(builder.Services, TrueLayerApiService.StandardHttpClientName);
            IHttpStandardResiliencePipelineBuilder dataClient =
                AddAggregatorClient(builder.Services, TrueLayerApiService.DataHttpClientName);

            if (dataRateLimiter is not null)
            {
                ThrottleClient(dataClient, dataRateLimiter);
            }

            // Enable Banking's limits are per account at each bank, so its client isn't throttled as a whole
            AddAggregatorClient(builder.Services, EnableBankingApiService.HttpClientName);
            AddAggregatorClient(builder.Services, PlaidApiService.HttpClientName);

            return builder;
        }
    }

    /// <summary>
    /// Lets <see cref="TrueLayerThrottlingOptions.MaxConcurrentCalls"/> calls be in flight and
    /// <see cref="TrueLayerThrottlingOptions.MaxCallsPerSecond"/> start each second. Calls over either limit queue in
    /// order rather than being refused. A limit of 0 is no limit.
    /// </summary>
    /// <param name="options">The limits.</param>
    /// <returns>Null when neither limit is set, the calls aren't throttled.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either limit is negative.</exception>
    public static RateLimiter? CreateDataRateLimiter(TrueLayerThrottlingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxConcurrentCalls);
        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxCallsPerSecond);

        List<RateLimiter> limiters = [];

        if (options.MaxConcurrentCalls > 0)
        {
            limiters.Add(new ConcurrencyLimiter(new ConcurrencyLimiterOptions
            {
                PermitLimit = options.MaxConcurrentCalls,
                QueueLimit = int.MaxValue,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            }));
        }

        if (options.MaxCallsPerSecond > 0)
        {
            limiters.Add(new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                TokenLimit = options.MaxCallsPerSecond,
                TokensPerPeriod = options.MaxCallsPerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                AutoReplenishment = true,
                QueueLimit = int.MaxValue,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            }));
        }

        if (limiters.Count == 0)
        {
            return null;
        }

        if (limiters.Count == 1)
        {
            return limiters[0];
        }

        return RateLimiter.CreateChained([.. limiters]);
    }

    /// <summary>
    /// How long to wait before retrying a refused (429) TrueLayer request: 15 seconds, then 30, then 45. Null for any
    /// other failure, which keeps the standard delay.
    /// </summary>
    /// <param name="statusCode">The failed request's status, null when it got no answer.</param>
    /// <param name="attemptNumber">The retry about to happen, from 0.</param>
    public static TimeSpan? TooManyRequestsDelay(HttpStatusCode? statusCode, int attemptNumber)
    {
        if (statusCode != HttpStatusCode.TooManyRequests)
        {
            return null;
        }

        return TooManyRequestsBackOffStep * (attemptNumber + 1);
    }

    /// <summary>
    /// TrueLayer's settings, from the <c>OPEN_BANKING_TRUELAYER_*</c> environment variables.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    private static TrueLayerOpenBankingConfiguration ReadTrueLayerConfiguration(IConfiguration configuration) => new()
    {
        BaseAuthUrl = configuration.GetValue<Uri>(FinTrackEnvironment.TrueLayerBaseAuthUrl),
        BaseDataUrl = configuration.GetValue<Uri>(FinTrackEnvironment.TrueLayerBaseDataUrl),
        AuthRedirectUrl = RedirectUrl(configuration, FinTrackEnvironment.TrueLayerAuthRedirectUrl),
        ClientId = configuration.GetValue<string>(FinTrackEnvironment.TrueLayerClientId),
        ClientSecret = configuration.GetValue<string>(FinTrackEnvironment.TrueLayerClientSecret),
        PublicIpAddress = configuration.GetValue<string>(FinTrackEnvironment.PublicIpAddress) ?? string.Empty
    };

    /// <summary>
    /// Enable Banking's settings, from the <c>OPEN_BANKING_ENABLE_BANKING_*</c> environment variables. The private key
    /// is read from its file now, so a wrong path stops FinTrack starting rather than the first connection.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <exception cref="InvalidOperationException">The private key's file can't be read.</exception>
    public static EnableBankingConfiguration ReadEnableBankingConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string? privateKeyPath = configuration.GetValue<string>(FinTrackEnvironment.EnableBankingPrivateKeyPath);
        string? privateKeyPem = null;
        if (!string.IsNullOrWhiteSpace(privateKeyPath))
        {
            try
            {
                privateKeyPem = File.ReadAllText(privateKeyPath);
            }
            catch (IOException exception)
            {
                throw new InvalidOperationException(
                    $"Enable Banking's private key can't be read from {privateKeyPath}.", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                throw new InvalidOperationException(
                    $"Enable Banking's private key can't be read from {privateKeyPath}.", exception);
            }
        }

        string countries = configuration.GetValue<string>(FinTrackEnvironment.EnableBankingCountries) ?? string.Empty;

        return new EnableBankingConfiguration
        {
            ApplicationId = configuration.GetValue<string>(FinTrackEnvironment.EnableBankingApplicationId),
            PrivateKeyPem = privateKeyPem,
            AuthRedirectUrl = RedirectUrl(configuration, FinTrackEnvironment.EnableBankingAuthRedirectUrl),
            Countries = [.. countries.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(static x => x.ToUpperInvariant())]
        };
    }

    /// <summary>
    /// Plaid's settings, from the <c>OPEN_BANKING_PLAID_*</c> environment variables. Its sandbox unless the
    /// environment is <c>production</c>, and the US and Canada unless countries are set.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <exception cref="InvalidOperationException">The environment is neither sandbox nor production.</exception>
    public static PlaidConfiguration ReadPlaidConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string? environment = configuration.GetValue<string>(FinTrackEnvironment.PlaidEnvironment);
        Uri baseUrl = PlaidConfiguration.SandboxBaseUrl;

        if (string.Equals(environment, "production", StringComparison.OrdinalIgnoreCase))
        {
            baseUrl = PlaidConfiguration.ProductionBaseUrl;
        }
        else if (!string.IsNullOrWhiteSpace(environment) &&
                 !string.Equals(environment, "sandbox", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{FinTrackEnvironment.PlaidEnvironment} should be sandbox or production, not {environment}.");
        }

        string countries = configuration.GetValue<string>(FinTrackEnvironment.PlaidCountries) ?? string.Empty;
        List<string> countryCodes = [.. countries.Split(',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static x => x.ToUpperInvariant())];

        if (countryCodes.Count == 0)
        {
            countryCodes = [.. PlaidConfiguration.DefaultCountries];
        }

        return new PlaidConfiguration
        {
            BaseUrl = baseUrl,
            ClientId = configuration.GetValue<string>(FinTrackEnvironment.PlaidClientId),
            Secret = configuration.GetValue<string>(FinTrackEnvironment.PlaidSecret),
            AuthRedirectUrl = RedirectUrl(configuration, FinTrackEnvironment.PlaidAuthRedirectUrl),
            Countries = countryCodes
        };
    }

    /// <summary>
    /// Where an aggregator sends the user back to. The setting when it's given, otherwise FinTrack's own Bank
    /// connections page at <see cref="FinTrackEnvironment.PublicUrl"/>, which finishes connecting by itself. Null when
    /// neither is set.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <param name="setting">The aggregator's redirect setting.</param>
    private static Uri? RedirectUrl(IConfiguration configuration, string setting)
    {
        Uri? configured = configuration.GetValue<Uri>(setting);
        if (configured is not null)
        {
            return configured;
        }

        return configuration.GetPublicAddress().LinkTo(BankConnectionsPath);
    }

    /// <summary>
    /// Registers an aggregator's client with its own standard resilience handler in place of the service defaults'
    /// one. It waits <see cref="TooManyRequestsDelay"/> before retrying a 429, rather than the few seconds it waits by
    /// default.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="clientName">The client's name.</param>
    /// <remarks>
    /// The defaults' handler can't be tuned per client it's registered for every client at once, so its options and
    /// pipeline are named <c>-standard</c> whichever client uses it. A handler added on the named client goes by
    /// <c>{clientName}-standard</c> and keeps its own retry and circuit breaker state.
    /// </remarks>
    private static IHttpStandardResiliencePipelineBuilder AddAggregatorClient(
        IServiceCollection services, string clientName)
    {
        IHttpClientBuilder client = services.AddHttpClient(clientName);

#pragma warning disable EXTEXP0001 // Experimental, but the supported way to replace the defaults' handler on one client
        client.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        return client.AddStandardResilienceHandler(options =>
        {
            options.Retry.UseJitter = true;
            options.Retry.DelayGenerator = static arguments => ValueTask.FromResult(
                TooManyRequestsDelay(arguments.Outcome.Result?.StatusCode, arguments.AttemptNumber));
            options.TotalRequestTimeout.Timeout = TotalRequestTimeout;
        });
    }

    /// <summary>
    /// Makes every request on the client wait for <paramref name="rateLimiter"/>. The standard handler limits before it
    /// starts the total request timeout, so time spent queuing doesn't count against it.
    /// </summary>
    /// <param name="client">The client's resilience handler.</param>
    /// <param name="rateLimiter">The limiter its requests wait for.</param>
    private static void ThrottleClient(IHttpStandardResiliencePipelineBuilder client, RateLimiter rateLimiter) =>
        client.Configure((options, services) =>
        {
            FinTrackMetrics metrics = services.GetRequiredService<FinTrackMetrics>();
            options.RateLimiter.RateLimiter = arguments =>
                AcquireAsync(rateLimiter, metrics, arguments.Context.CancellationToken);
        });

    /// <summary>
    /// Waits for <paramref name="rateLimiter"/>, recording how long the call queued, see
    /// <see cref="FinTrackMetrics.TrueLayerThrottled"/>.
    /// </summary>
    /// <param name="rateLimiter">The limiter to wait for.</param>
    /// <param name="metrics">Records how long it waited.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async ValueTask<RateLimitLease> AcquireAsync(RateLimiter rateLimiter, FinTrackMetrics metrics,
        CancellationToken cancellationToken)
    {
        long startedAt = Stopwatch.GetTimestamp();
        RateLimitLease lease = await rateLimiter.AcquireAsync(1, cancellationToken);
        metrics.TrueLayerThrottled(Stopwatch.GetElapsedTime(startedAt));
        return lease;
    }
}
