using System.Net;
using System.Text;
using System.Text.Json;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.Plaid;
using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Notifications.Webhooks;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.Plaid;

public class PlaidApiServiceTests : UnitTestBase
{
    [Test]
    public async Task CreateLinkTokenAsync_SendsTheCredentialsInHeadersAndTheRequestInSnakeCase()
    {
        // Arrange
        string? body = null;

        RecordingHandler handler = new(request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            return Json("""
                {"link_token": "link-1", "hosted_link_url": "https://hosted.plaid.example.test/link-1",
                 "expiration": "2026-03-02T13:00:00Z", "request_id": "r"}
                """);
        });

        PlaidApiService subject = BuildSubject(handler);

        // Act
        PlaidLinkToken link = await subject.CreateLinkTokenAsync(new PlaidLinkTokenRequest
        {
            ClientName = "FinTrack",
            Language = "en",
            CountryCodes = ["US"],
            User = new PlaidLinkUser { ClientUserId = "user" },
            Products = ["transactions"],
            HostedLink = new PlaidHostedLink { CompletionRedirectUri = "https://localhost/callback" }
        }, CancellationToken);

        // Assert
        HttpRequestMessage request = handler.Requests.Single();
        using JsonDocument sent = JsonDocument.Parse(body!);
        JsonElement root = sent.RootElement;

        using (Assert.Multiple())
        {
            await Assert.That(request.Method).IsEqualTo(HttpMethod.Post);
            await Assert.That(request.RequestUri!.ToString()).IsEqualTo("https://plaid.example.test/link/token/create");
            await Assert.That(request.Headers.GetValues("PLAID-CLIENT-ID").Single()).IsEqualTo("client");
            await Assert.That(request.Headers.GetValues("PLAID-SECRET").Single()).IsEqualTo("secret");

            await Assert.That(request.Headers.GetValues("Plaid-Version").Single())
                .IsEqualTo(PlaidApiService.ApiVersion);

            await Assert.That(root.GetProperty("client_name").GetString()).IsEqualTo("FinTrack");
            await Assert.That(root.GetProperty("user").GetProperty("client_user_id").GetString()).IsEqualTo("user");

            await Assert.That(root.GetProperty("hosted_link").GetProperty("completion_redirect_uri").GetString())
                .IsEqualTo("https://localhost/callback");

            await Assert.That(root.TryGetProperty("access_token", out _)).IsFalse();
            await Assert.That(link.LinkToken).IsEqualTo("link-1");
            await Assert.That(link.HostedLinkUrl).IsEqualTo("https://hosted.plaid.example.test/link-1");
        }
    }

    [Test]
    public async Task GetTransactionsAsync_ReadsEveryPageOfTheAccounts()
    {
        // Arrange
        List<JsonElement> sent = [];

        RecordingHandler handler = new(request =>
        {
            using JsonDocument document = JsonDocument.Parse(request.Content!.ReadAsStringAsync().GetAwaiter()
                .GetResult());
            JsonElement root = document.RootElement.Clone();
            sent.Add(root);

            if (root.GetProperty("options").GetProperty("offset").GetInt32() == 0)
            {
                return Json($$"""
                    {"transactions": [{{Transaction("t-1")}}, {{Transaction("t-2")}}], "total_transactions": 3}
                    """);
            }

            return Json($$"""{"transactions": [{{Transaction("t-3")}}], "total_transactions": 3}""");
        });

        PlaidApiService subject = BuildSubject(handler);

        // Act
        List<PlaidTransaction> transactions = await subject.GetTransactionsAsync("access-1", "account-1",
            new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 2), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transactions.Select(static x => x.TransactionId)).IsEquivalentTo(["t-1", "t-2", "t-3"]);

            await Assert.That(sent.Select(static x => x.GetProperty("options").GetProperty("offset").GetInt32()))
                .IsEquivalentTo([0, 2]);

            await Assert.That(sent[0].GetProperty("start_date").GetString()).IsEqualTo("2026-01-01");
            await Assert.That(sent[0].GetProperty("end_date").GetString()).IsEqualTo("2026-03-02");

            await Assert.That(sent[0].GetProperty("options").GetProperty("account_ids")[0].GetString())
                .IsEqualTo("account-1");
        }
    }

    [Test]
    public async Task Refused_ThrowsWithPlaidsErrorCode()
    {
        // Arrange
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""
                {"error_type": "ITEM_ERROR", "error_code": "ITEM_LOGIN_REQUIRED", "error_message": "m"}
                """, Encoding.UTF8, "application/json")
        });

        PlaidApiService subject = BuildSubject(handler);

        // Act & Assert
        HttpRequestException? exception = await Assert.That(() => subject.GetItemAsync("access-1", CancellationToken))
            .Throws<HttpRequestException>();

        await Assert.That(exception!.Message).Contains("ITEM_LOGIN_REQUIRED");
    }

    [Test]
    public async Task NotSetUp_Throws()
    {
        // Arrange
        RecordingHandler handler = new(_ => Json("{}"));
        PlaidApiService subject = new(new PlaidConfiguration(), new HandlerClientFactory(handler));

        // Act & Assert
        await Assert.That(() => subject.GetItemAsync("access-1", CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task RemoveItemAsync_PostsTheAccessTokenToItemRemove()
    {
        // Arrange
        string? body = null;

        RecordingHandler handler = new(request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json("""{"request_id": "r"}""");
        });

        // Act
        await BuildSubject(handler).RemoveItemAsync("access-1", CancellationToken);

        // Assert
        HttpRequestMessage request = handler.Requests.Single();

        using (Assert.Multiple())
        {
            await Assert.That(request.RequestUri!.ToString()).IsEqualTo("https://plaid.example.test/item/remove");
            await Assert.That(body).Contains("\"access_token\":\"access-1\"");
        }
    }

    private static PlaidApiService BuildSubject(RecordingHandler handler) => new(new PlaidConfiguration
    {
        BaseUrl = new Uri("https://plaid.example.test/"),
        ClientId = "client",
        Secret = "secret",
        AuthRedirectUrl = new Uri("https://localhost/callback"),
        Countries = ["US"]
    }, new HandlerClientFactory(handler));

    private static string Transaction(string id) => $$"""
        {"transaction_id": "{{id}}", "account_id": "account-1", "amount": 1.5, "iso_currency_code": "USD",
         "date": "2026-02-01", "name": "Shop", "pending": false}
        """;

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
}
