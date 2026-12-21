using System.Net;
using System.Net.Http.Headers;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Tests.Integration.Http;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace FinanceTracker.Tests.Integration.Ai;

/// <summary>
/// The AI module's MCP server at /mcp, reached with a token made for AI clients and only such a token. In the AI
/// build only.
/// </summary>
[Category("AiModule")]
public class McpServerTests : McpTestBase
{
    [Test]
    public async Task ListTools_WithAnAiToken_OffersEveryReadOnlyTool()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        await using McpClient client = await ConnectAsync(await TokenForAsync(user, TokenScope.Ai));

        // Act
        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(tools.Select(static x => x.Name)).IsEquivalentTo([
                "list_accounts", "list_tags", "get_budgets", "get_one_off_budgets", "get_totals",
                    "get_spending_breakdown",
                "compare_periods", "get_bills", "get_upcoming_payments", "get_net_worth", "get_savings_goals",
                "search_transactions", "get_debts", "get_today", "list_banks", "get_balance_history",
                "get_regular_payments", "get_days", "get_events", "get_pay", "get_rules", "list_bills",
                "get_payday_allocation", "get_cash_flow_forecast", "get_yearly_costs", "get_trends",
                "compare_categories", "get_needs_and_wants", "get_places", "get_inflation", "get_daily_spending",
                    "get_health",
                "get_money_owed", "get_unusual_activity", "get_settle_up", "get_asset_costs",
                    "get_net_worth_projection",
                "get_renewals",
                // Save nothing, a draft only fills in a link for the user to check and save
                "draft_rule", "draft_saved_view"
            ]);

            await Assert.That(tools.All(static x => x.ProtocolTool.Annotations?.ReadOnlyHint == true)).IsTrue();
        }
    }

    [Test]
    public async Task CallTool_ArgumentItDoesntTake_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        await using McpClient client = await ConnectAsync(user);

        // Act
        CallToolResult result = await client.CallToolAsync("get_totals",
            new Dictionary<string, object?> { ["shop"] = "City Rail" }, cancellationToken: CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.IsError).IsTrue();
            await Assert.That(result.Content.OfType<TextContentBlock>().Single().Text).Contains("doesn't take shop");
        }
    }

    [Test]
    public async Task CallTool_WithAnAiToken_AnswersForThatUser()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        await using McpClient client = await ConnectAsync(await TokenForAsync(user, TokenScope.Ai));

        // Act
        CallToolResult result = await client.CallToolAsync("get_debts", cancellationToken: CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.IsError).IsNotEqualTo(true);
            await Assert.That(result.Content).IsNotEmpty();
        }
    }

    [Test]
    public async Task Mcp_AiTokenButAiTurnedOff_IsRefusedAsSignedOut()
    {
        // Arrange, turned on then off again
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        string token = await TokenForAsync(user, TokenScope.Ai);
        await Ai(user).ChangeOptInAsync(new ChangeAiOptIn { OptedIn = false }, CancellationToken);

        // Act
        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, McpPath, token, Initialize());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
        }
    }

    [Test]
    public async Task Mcp_AiTokenButAiNeverTurnedOn_IsRefusedAsSignedOut()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        string token = await TokenForAsync(user, TokenScope.Ai);

        // Act
        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, McpPath, token, Initialize());

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    [Arguments("GET")]
    [Arguments("POST")]
    [Arguments("DELETE")]
    public async Task Mcp_NotAnMcpRequestWithoutAToken_IsRefusedNotSentToSignIn(string method)
    {
        // Act, a GET, or a POST that isn't JSON, matches none of the MCP server's own endpoints
        using HttpResponseMessage response = await SendAsync(new HttpMethod(method), McpPath, token: null,
            mcpHeaders: false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
        }
    }

    [Test]
    public async Task Mcp_GetWithAnAiToken_IsNotAllowed()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        string token = await TokenForAsync(user, TokenScope.Ai);

        // Act
        using HttpResponseMessage response = await SendAsync(HttpMethod.Get, McpPath, token, mcpHeaders: false);

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.MethodNotAllowed);
    }

    [Test]
    public async Task Mcp_WithAReadToken_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        string token = await TokenForAsync(user, TokenScope.Read);

        // Act
        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, McpPath, token, Initialize());

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Mcp_WithoutAToken_IsRefused()
    {
        // Act
        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, McpPath, token: null, Initialize());

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Mcp_WithTheBrowsersCookie_IsRefused()
    {
        // Arrange, signed in in the browser's way but with no token
        SignedInUser user = await RegisterUserAsync();
        using HttpRequestMessage request = new(HttpMethod.Post, McpPath);
        request.Content = JsonContent.Create(Initialize());

        // Act
        using HttpResponseMessage response =
            await user.Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken);

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Api_WithAnAiToken_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(aiOn: true);
        string token = await TokenForAsync(user, TokenScope.Ai);

        // Act, an endpoint a reading token may use
        using HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"/{ApiRoutes.Calendar}/events", token);

        // Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// The first message an MCP client sends.
    /// </summary>
    private static object Initialize() => new
    {
        jsonrpc = "2.0",
        id = 1,
        method = "initialize",
        @params = new
        {
            protocolVersion = "2025-06-18",
            capabilities = new { },
            clientInfo = new { name = "placeholder-client", version = "1.0" }
        }
    };

    /// <summary>
    /// Sends a request with only <paramref name="token"/>, no cookie and none of the app's headers, accepting what an
    /// MCP client does unless <paramref name="mcpHeaders"/> is false.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token,
        object? body = null, bool mcpHeaders = true)
    {
        using FinTrackClient client = CreateClient();
        using HttpRequestMessage request = new(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (mcpHeaders)
        {
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.Accept.ParseAdd("text/event-stream");
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        HttpResponseMessage response =
            await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken);

        await response.Content.LoadIntoBufferAsync(CancellationToken);

        return response;
    }
}
