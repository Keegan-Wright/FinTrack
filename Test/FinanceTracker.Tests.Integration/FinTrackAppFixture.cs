#if FINTRACK_AI
using FinanceTracker.Tests.Integration.Ai;
using FinanceTracker.Tests.Integration.Ai.Evaluation;
#endif
using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Testing;
using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Persistence;
using FinanceTracker.Tests.Integration.Auth;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Integration.OpenBanking;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TUnit.Aspire;

namespace FinanceTracker.Tests.Integration;

/// <summary>
/// Runs the AppHost once per test session. Postgres starts without a data volume, TrueLayer is
/// replaced with <see cref="FakeTrueLayer"/> and the app is given throwaway secrets
/// </summary>
public sealed class FinTrackAppFixture : AspireFixture<Projects.FinanceTracker_AppHost>
{
    public static readonly EncryptionConfiguration EncryptionConfiguration = TestEncryptionKeys.Keyring();

    /// <summary>
    /// The test container's connection limit the app's pool of up to 100, the tests' and the background jobs', with
    /// room over.
    /// </summary>
    internal const int MaxConnections = 300;

    /// <summary>
    /// The most connections the tests themselves open, for seeding and asserting.
    /// </summary>
    private const int TestMaxPoolSize = 30;

    public FakeTrueLayer TrueLayer { get; } = new();

    /// <summary>
    /// The folder the app keeps documents' files in for the session, deleted after it.
    /// </summary>
    public string DocumentsFolder { get; } =
        Path.Combine(Path.GetTempPath(), $"fintrack-test-documents-{Guid.NewGuid():N}");

    /// <summary>
    /// The OIDC provider the app's single sign on goes to, see <see cref="FakeOidcProvider"/>.
    /// </summary>
    public FakeOidcProvider Oidc { get; } = new();

    public IDbContextFactory<FinanceTrackerContext> DbContextFactory { get; private set; } = null!;

    public Uri WebBaseAddress { get; private set; } = null!;

    /// <summary>
    /// The test database's connection string, for another copy of the app to share it, see
    /// <c>PerformanceImage</c>.
    /// </summary>
    public string DatabaseConnectionString { get; private set; } = null!;

    /// <summary>
    /// The mail catcher the app sends notification emails to, see <see cref="MailCatcher"/>.
    /// </summary>
    public MailCatcher Mail { get; private set; } = null!;

    /// <summary>
    /// The session's first registered user, so its admin. Registered before any test runs, which leaves every user a
    /// test registers a non-admin.
    /// </summary>
    public SignedInUser FirstUser { get; private set; } = null!;

    protected override string[] Args =>
    [
        $"--Encryption:Keys={TestEncryptionKeys.Serialise(EncryptionConfiguration)}",
        $"--Encryption:CurrentKeyId={EncryptionConfiguration.CurrentKeyId}",
        $"--OpenBanking:TrueLayer:BaseAuthUrl={TrueLayer.AuthUrl}",
        $"--OpenBanking:TrueLayer:BaseDataUrl={TrueLayer.DataUrl}",
        $"--OpenBanking:TrueLayer:AuthRedirectUrl={TrueLayer.AuthUrl}redirect",
        $"--OpenBanking:TrueLayer:ClientId={FakeTrueLayer.ClientId}",
        $"--OpenBanking:TrueLayer:ClientSecret={FakeTrueLayer.ClientSecret}",
        "--OpenBanking:TrueLayer:PublicIpAddress=127.0.0.1",
        // Only the fake TrueLayer, whatever other aggregators the developer's user secrets set up
        "--OpenBanking:EnableBanking:ApplicationId=",
        "--OpenBanking:Plaid:ClientId=",
        // A free port, so the tests run beside the app running locally
        "--Postgres:Port=",
        "--OIDC:Authority=",
        "--OIDC:ClientId=",
        "--OIDC:ClientSecret=",
        // Backups stay off whatever the developer's user secrets say, the backup tests set up their own
        "--Backups:Path=",
        // The AI build's tests use a stand in rather than starting Ollama, see FakeOllama
        "--Ollama:Enabled=false"
    ];

#if FINTRACK_AI
    /// <summary>
    /// The Ollama server the app's AI runs on, see <see cref="FakeOllama"/>.
    /// </summary>
    public FakeOllama Ollama { get; } = new();

#endif
    protected override TimeSpan ResourceTimeout => TestTimeouts.Startup;

    protected override AspireFixtureOptions Options => new() { RetainResourceLogs = true };

    protected override void ConfigureBuilder(IDistributedApplicationTestingBuilder builder)
    {
        // Each run gets a fresh container rather than the dev data volume
        foreach (IResource resource in builder.Resources.Where(x => x.Name is FinTrackResources.Postgres))
        {
            foreach (ContainerMountAnnotation mount in resource.Annotations.OfType<ContainerMountAnnotation>().ToList())
            {
                resource.Annotations.Remove(mount);
            }

            // Tests run in parallel against the app's pool and the test pool at once, more than Postgres' default 100
            builder.CreateResourceBuilder((PostgresServerResource)resource)
                .WithArgs("-c", $"max_connections={MaxConnections}");
        }

        // The app only reports healthy once it has migrated and is serving requests
        DotnetProjectResource web =
            builder.Resources.OfType<DotnetProjectResource>().Single(x => x.Name == FinTrackResources.Web);

        builder.CreateResourceBuilder(web).WithHttpHealthCheck("/health")
            // Lets each test's requests move the clock, see TestClock
            .WithEnvironment(FinTrackEnvironment.TestClock, "true")
            // Webhooks go to a catcher on this machine, see WebhookCatcher
            .WithEnvironment(FinTrackEnvironment.WebhookAllowPrivate, "true")
            // Every test signs in and invites from this machine, more than the limits let one address
            .WithEnvironment(FinTrackEnvironment.SignInsPerMinute, "100000")
            .WithEnvironment(FinTrackEnvironment.InvitesPerHour, "100000")
            .WithEnvironment(FinTrackEnvironment.TokenFailuresPerHour, "100000")
            // Single sign on goes to the stand in provider, which is plain http, see FakeOidcProvider. Set here rather
            // than through the AppHost's OIDC parameters, which the args leave empty so no real provider is used
            .WithEnvironment(FinTrackEnvironment.OidcAuthority, Oidc.Issuer)
            .WithEnvironment(FinTrackEnvironment.OidcClientId, FakeOidcProvider.ClientId)
            .WithEnvironment(FinTrackEnvironment.OidcClientSecret, FakeOidcProvider.ClientSecret)
            .WithEnvironment(FinTrackEnvironment.OidcAllowHttp, "true")
            // Not the folder a locally run app keeps its documents in
            .WithEnvironment(FinTrackEnvironment.DocumentsPath, DocumentsFolder);

#if FINTRACK_AI

        // A real Ollama only when models are being evaluated, see AiEvaluationTests
        builder.CreateResourceBuilder(web)
            .WithEnvironment("AI_ENABLED", "true")
            .WithEnvironment("MCP_ENABLED", "true")
            .WithEnvironment("CHAT_ENABLED", "true")
            .WithEnvironment("OLLAMA_ENDPOINT", EvaluationSettings.Endpoint ?? Ollama.Address);

#endif
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        // The app redirects plain http to https, so tests talk to it over https directly
        WebBaseAddress = App.GetEndpoint(FinTrackResources.Web, "https");
        Mail = new MailCatcher(App.GetEndpoint(FinTrackResources.Mail, "http"));

        string? connectionString = await GetConnectionStringAsync(FinTrackResources.Database);
        DatabaseConnectionString = connectionString!;

        // Seeding and asserting needs few connections, leaving the rest to the app
        NpgsqlConnectionStringBuilder connection = new(connectionString) { MaxPoolSize = TestMaxPoolSize };

        DbContextOptions<FinanceTrackerContext> options = new DbContextOptionsBuilder<FinanceTrackerContext>()
            .UseIdentitySchema()
            .UseNpgsql(connection.ConnectionString)
            .Options;

        DbContextFactory = new NpgsqlDbContextFactory(options, new ColumnEncryptionService(EncryptionConfiguration));

        FirstUser = await RegisterFirstUserAsync();
    }

    private async Task<SignedInUser> RegisterFirstUserAsync()
    {
        string username = $"first-{Guid.NewGuid():N}";
        FinTrackClient client = new(WebBaseAddress);

        HttpResponseMessage response =
            await client.RegisterAsync(username, SignedInUser.DefaultPassword, CancellationToken.None);

        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Registering the first user returned {response.StatusCode}");
        }

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync();
        Guid userId = await context.Users.Where(x => x.UserName == username).Select(x => x.Id).SingleAsync();

        return new SignedInUser(username, userId, client);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        if (Directory.Exists(DocumentsFolder))
        {
            Directory.Delete(DocumentsFolder, recursive: true);
        }

        TrueLayer.Dispose();
        Oidc.Dispose();
#if FINTRACK_AI
        Ollama.Dispose();
#endif
        Mail.Dispose();
    }
}
