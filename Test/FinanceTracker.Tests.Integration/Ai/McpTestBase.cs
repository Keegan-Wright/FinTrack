#if FINTRACK_AI
using System.Globalization;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Client.Ai;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Account.Tokens;
using FinanceTracker.Tests.Integration.Http;
using ModelContextProtocol.Client;

namespace FinanceTracker.Tests.Integration.Ai;

/// <summary>
/// Base for tests that reach the app's MCP server as an AI client would.
/// </summary>
public abstract class McpTestBase : IntegrationTestBase
{
    protected const string McpPath = "/mcp";

    /// <summary>
    /// A new user, with AI turned on when <paramref name="aiOn"/>, whose clock reads <paramref name="at"/> when given.
    /// </summary>
    protected async Task<SignedInUser> RegisterUserAsync(bool aiOn, DateTimeOffset? at = null)
    {
        SignedInUser user = await RegisterUserAsync(at: at);
        if (aiOn)
        {
            await Ai(user).ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);
        }

        return user;
    }

    /// <summary>
    /// The AI API as <paramref name="user"/>, through the browser's own client.
    /// </summary>
    protected AiApiClient Ai(SignedInUser user) => new(ApiFor(user).Get<IHttpClientFactory>());

    /// <summary>
    /// An MCP client connected to the app as <paramref name="user"/>, on their clock.
    /// </summary>
    protected async Task<McpClient> ConnectAsync(SignedInUser user) =>
        await ConnectAsync(await TokenForAsync(user, TokenScope.Ai), user.ClockOffset);

    /// <summary>
    /// An MCP client connected to the app with <paramref name="token"/>, as an AI client would be.
    /// </summary>
    protected async Task<McpClient> ConnectAsync(string token, TimeSpan clockOffset = default)
    {
        Dictionary<string, string> headers = new() { ["Authorization"] = $"Bearer {token}" };
        if (clockOffset != TimeSpan.Zero)
        {
            headers["Cookie"] =
                $"{TestClock.Cookie}={clockOffset.TotalSeconds.ToString(CultureInfo.InvariantCulture)}";
        }

        HttpClientTransportOptions options = new()
        {
            Endpoint = new Uri(App.WebBaseAddress, McpPath),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = headers
        };
        HttpClient http = new(new HttpClientHandler
        {
            // The clock's cookie is sent as a header
            UseCookies = false,
            // The app is served with the local ASP.NET development certificate, which may not be trusted
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        });
        HttpClientTransport transport = new(options, http, ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, cancellationToken: CancellationToken);
    }

    /// <summary>
    /// A new token of <paramref name="scope"/> for <paramref name="user"/>, made in the database as the app will.
    /// </summary>
    /// <returns>The whole token, as the user would be shown it.</returns>
    protected async Task<string> TokenForAsync(SignedInUser user, TokenScope scope)
    {
        IssuedToken issued = PersonalAccessTokenFormat.Issue();
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        context.PersonalAccessTokens.Add(new PersonalAccessToken(user.UserId, "Placeholder AI client",
            issued.LookupId, issued.SecretHash, expiresAt: null, scope));
        await context.SaveChangesAsync(CancellationToken);
        return issued.Token;
    }
}
#endif
