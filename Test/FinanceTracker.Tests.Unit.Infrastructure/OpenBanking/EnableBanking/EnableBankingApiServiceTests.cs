using System.Net;
using System.Text;
using System.Text.Json;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;
using FinanceTracker.Tests.Unit.Shared;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.EnableBanking;

public class EnableBankingApiServiceTests : UnitTestBase
{
    private const string ApplicationToken = "signed-application-token";

    [Test]
    public async Task GetBanksAsync_AsksForPersonalAccountBanksInTheCountry()
    {
        // Arrange
        RecordingHandler handler = new(_ => Json("""
            {"aspsps": [{"name": "Example Bank", "country": "FI", "logo": "https://logos.example.test/bank.png",
              "psu_types": ["personal"], "auth_methods": [], "maximum_consent_validity": 15552000, "beta": false}]}
            """));
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        List<EnableBankingBank> banks = await subject.GetBanksAsync("FI", CancellationToken);

        // Assert
        HttpRequestMessage request = handler.Requests.Single();
        using (Assert.Multiple())
        {
            await Assert.That(request.RequestUri!.ToString())
                .IsEqualTo("https://api.example.test/aspsps?psu_type=personal&service=AIS&country=FI");
            await Assert.That(request.Headers.Authorization!.Scheme).IsEqualTo("Bearer");
            await Assert.That(request.Headers.Authorization.Parameter).IsEqualTo(ApplicationToken);
            await Assert.That(banks.Single().Name).IsEqualTo("Example Bank");
            await Assert.That(banks.Single().MaximumConsentValidity).IsEqualTo(15552000);
        }
    }

    [Test]
    public async Task StartAuthorisationAsync_PostsTheRequestInSnakeCase()
    {
        // Arrange
        string? body = null;
        RecordingHandler handler = new(request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            return Json("""
                {"url": "https://bank.example.test/consent", "authorization_id": "id", "psu_id_hash": "h"}
                """);
        });
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        EnableBankingAuthorisation authorisation = await subject.StartAuthorisationAsync(new()
        {
            Access = new EnableBankingAccess
            {
                ValidUntil = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero),
                Balances = true,
                Transactions = true
            },
            Aspsp = new EnableBankingBankReference { Name = "Example Bank", Country = "FI" },
            State = "state",
            RedirectUrl = new Uri("https://localhost/callback"),
            PsuType = "personal"
        }, CancellationToken);

        // Assert
        using JsonDocument sent = JsonDocument.Parse(body!);
        JsonElement root = sent.RootElement;
        using (Assert.Multiple())
        {
            await Assert.That(handler.Requests.Single().RequestUri!.AbsolutePath).IsEqualTo("/auth");
            await Assert.That(root.GetProperty("access").GetProperty("valid_until").GetDateTimeOffset())
                .IsEqualTo(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero));
            await Assert.That(root.GetProperty("aspsp").GetProperty("name").GetString()).IsEqualTo("Example Bank");
            await Assert.That(root.GetProperty("redirect_url").GetString()).IsEqualTo("https://localhost/callback");
            await Assert.That(root.GetProperty("psu_type").GetString()).IsEqualTo("personal");
            await Assert.That(authorisation.Url).IsEqualTo("https://bank.example.test/consent");
        }
    }

    [Test]
    public async Task AuthoriseSessionAsync_ReadsTheSessionAndItsAccounts()
    {
        // Arrange
        RecordingHandler handler = new(_ => Json("""
            {"session_id": "session-1", "psu_type": "personal",
             "aspsp": {"name": "Example Bank", "country": "FI"},
             "access": {"valid_until": "2026-09-01T00:00:00.000000+00:00"},
             "accounts": [{"uid": "uid-1", "identification_hash": "hash-1", "identification_hashes": ["hash-1"],
               "account_id": {"iban": "FI0000000000000001"}, "name": "Everyday", "cash_account_type": "CACC",
               "currency": "EUR"}]}
            """));
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        EnableBankingSession session = await subject.AuthoriseSessionAsync("code", CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(handler.Requests.Single().RequestUri!.AbsolutePath).IsEqualTo("/sessions");
            await Assert.That(session.SessionId).IsEqualTo("session-1");
            await Assert.That(session.Access.ValidUntil)
                .IsEqualTo(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero));
            await Assert.That(session.Accounts.Single().AccountId!.Iban).IsEqualTo("FI0000000000000001");
            await Assert.That(session.Accounts.Single().CashAccountType).IsEqualTo("CACC");
        }
    }

    [Test]
    public async Task GetBalancesAsync_ReadsAmountsSentAsStrings()
    {
        // Arrange
        RecordingHandler handler = new(_ => Json("""
            {"balances": [{"name": "Booked", "balance_type": "CLBD",
              "balance_amount": {"currency": "EUR", "amount": "1234.56"}, "reference_date": "2026-03-01"}]}
            """));
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        List<EnableBankingBalance> balances = await subject.GetBalancesAsync("uid-1", CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(handler.Requests.Single().RequestUri!.AbsolutePath)
                .IsEqualTo("/accounts/uid-1/balances");
            await Assert.That(balances.Single().BalanceAmount.Amount).IsEqualTo(1234.56m);
            await Assert.That(balances.Single().ReferenceDate).IsEqualTo(new DateOnly(2026, 3, 1));
        }
    }

    [Test]
    public async Task GetTransactionsAsync_FollowsEveryContinuationKey()
    {
        // Arrange
        RecordingHandler handler = new(request =>
        {
            if (request.RequestUri!.Query.Contains("continuation_key=next", StringComparison.Ordinal))
            {
                return Json("""
                    {"transactions": [{"transaction_amount": {"currency": "EUR", "amount": "2.00"},
                      "credit_debit_indicator": "DBIT", "status": "BOOK"}], "continuation_key": null}
                    """);
            }

            return Json("""
                {"transactions": [{"transaction_amount": {"currency": "EUR", "amount": "1.00"},
                  "credit_debit_indicator": "DBIT", "status": "BOOK"}], "continuation_key": "next"}
                """);
        });
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        List<EnableBankingTransaction> transactions =
            await subject.GetTransactionsAsync("uid-1", new DateOnly(2026, 2, 1), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(handler.Requests.Count).IsEqualTo(2);
            await Assert.That(handler.Requests[0].RequestUri!.Query).IsEqualTo("?date_from=2026-02-01");
            await Assert.That(transactions.Select(static x => x.TransactionAmount.Amount))
                .IsEquivalentTo([1.00m, 2.00m]);
        }
    }

    [Test]
    public async Task GetTransactionsAsync_NoStart_AsksForAllTheBankHas()
    {
        // Arrange
        RecordingHandler handler = new(_ => Json("""{"transactions": []}"""));
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        await subject.GetTransactionsAsync("uid-1", null, CancellationToken);

        // Assert
        await Assert.That(handler.Requests.Single().RequestUri!.Query).IsEqualTo("?strategy=longest");
    }

    [Test]
    public async Task GetSessionAsync_Refused_ThrowsWithEnableBankingsErrorCode()
    {
        // Arrange
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent("""{"message": "Session expired", "code": 422, "error": "EXPIRED_SESSION"}""",
                Encoding.UTF8, "application/json")
        });
        EnableBankingApiService subject = BuildSubject(handler);

        // Act
        HttpRequestException? exception =
            await Assert.ThrowsAsync<HttpRequestException>(() => subject.GetSessionAsync("session-1",
                CancellationToken));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
            await Assert.That(exception.Message).Contains("EXPIRED_SESSION");
        }
    }

    [Test]
    public async Task GetSessionAsync_RefusedWithoutJson_StillThrows()
    {
        // Arrange
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("<html>Bad gateway</html>", Encoding.UTF8, "text/html")
        });
        EnableBankingApiService subject = BuildSubject(handler);

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => subject.GetSessionAsync("session-1", CancellationToken));
    }

    private static EnableBankingApiService BuildSubject(RecordingHandler handler)
    {
        IEnableBankingApplicationToken token = Substitute.For<IEnableBankingApplicationToken>();
        token.Current().Returns(ApplicationToken);

        EnableBankingConfiguration configuration = new() { BaseUrl = new Uri("https://api.example.test/") };

        return new EnableBankingApiService(configuration, token, new HandlerClientFactory(handler));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    /// <summary>
    /// Answers each request with <paramref name="respond"/>, keeping the requests.
    /// </summary>
    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    /// <summary>
    /// A client factory whose clients all go through <paramref name="handler"/>.
    /// </summary>
    private sealed class HandlerClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
