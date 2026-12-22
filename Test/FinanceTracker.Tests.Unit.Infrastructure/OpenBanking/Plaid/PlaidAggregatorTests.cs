using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.Plaid;
using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.Plaid;

public class PlaidAggregatorTests : UnitTestBase
{
    private const string AccessToken = "access-1";

    private const string State = "sign-in-state";

    private static readonly DateTime Now = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private readonly IPlaidApiService _plaidApiService = Substitute.For<IPlaidApiService>();

    private readonly HybridCache _hybridCache = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider()
        .GetRequiredService<HybridCache>();

    [Before(Test)]
    public void GivenALinkAndAConnection()
    {
        _plaidApiService.CreateLinkTokenAsync(Arg.Any<PlaidLinkTokenRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PlaidLinkToken { LinkToken = "link-1", HostedLinkUrl = "https://hosted.plaid.example.test" });

        _plaidApiService.GetItemAsync(AccessToken, Arg.Any<CancellationToken>())
            .Returns(new PlaidItem { ItemId = "item-1", InstitutionId = "ins_1" });

        _plaidApiService.GetAccountsAsync(AccessToken, Arg.Any<CancellationToken>()).Returns(
        [
            PlaidAccount("checking-1", "depository", "checking", available: 90, current: 100),
            PlaidAccount("savings-1", "depository", "savings", available: null, current: 500),
            PlaidAccount("card-1", "credit", "credit card", available: 700, current: 300, limit: 1000)
        ]);
    }

    [Test]
    public async Task IsConfigured_FollowsItsSettings()
    {
        // Arrange
        PlaidAggregator configured = BuildSubject();

        PlaidAggregator notConfigured = new(_plaidApiService, new PlaidConfiguration(), _hybridCache,
            new FixedTimeProvider(Now));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(configured.IsConfigured).IsTrue();
            await Assert.That(notConfigured.IsConfigured).IsFalse();
            await Assert.That(configured.ConnectsOneBankAtATime).IsTrue();
            await Assert.That(configured.GivesRecurringPayments).IsFalse();
        }
    }

    [Test]
    public async Task GetBanksAsync_OffersOneChoiceAsTheBankIsPickedOnPlaidsPage()
    {
        // Act
        List<OpenBankingProvider> banks = await BuildSubject().GetBanksAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(banks.Single().ProviderId).IsEqualTo(PlaidAggregator.AnyBankId);
            await Assert.That(banks.Single().Country).IsEqualTo("us, ca");
            await Assert.That(banks.Single().StandsForAnyBank).IsTrue();
        }
    }

    [Test]
    public async Task GetAuthUrlAsync_MakesALinkThatComesBackWithTheStateAsTheCode()
    {
        // Act
        string url = await BuildSubject().GetAuthUrlAsync([PlaidAggregator.AnyBankId], ["accounts"], State,
            CancellationToken);

        // Assert
        PlaidLinkTokenRequest request = CreatedLink();

        using (Assert.Multiple())
        {
            await Assert.That(url).IsEqualTo("https://hosted.plaid.example.test");
            await Assert.That(request.Products).IsEquivalentTo(["transactions"]);
            await Assert.That(request.Transactions?.DaysRequested).IsEqualTo(730);
            await Assert.That(request.AccessToken).IsNull();
            await Assert.That(request.CountryCodes).IsEquivalentTo(["US", "CA"]);

            await Assert.That(request.HostedLink.CompletionRedirectUri)
                .IsEqualTo($"https://localhost/callback?code={State}&state={State}");
        }
    }

    [Test]
    public async Task GetAuthUrlAsync_ForAParticularBank_Throws()
    {
        // Act & Assert
        await Assert.That(() => BuildSubject().GetAuthUrlAsync(["ins_1"], ["accounts"], State, CancellationToken))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task ExchangeCodeAsync_AfterConnecting_ExchangesTheLinksPublicToken()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();
        await subject.GetAuthUrlAsync([PlaidAggregator.AnyBankId], ["accounts"], State, CancellationToken);
        GivenTheLinkConnected("public-1");

        _plaidApiService.ExchangePublicTokenAsync("public-1", Arg.Any<CancellationToken>())
            .Returns(new PlaidPublicTokenExchange { AccessToken = AccessToken, ItemId = "item-1" });

        // Act
        AggregatorTokens tokens = await subject.ExchangeCodeAsync(State, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(tokens.AccessToken).IsEqualTo(AccessToken);
            await Assert.That(tokens.RefreshToken).IsEqualTo(AccessToken);
            await Assert.That(tokens.ExpiresInSeconds).IsEqualTo((int)TimeSpan.FromDays(1).TotalSeconds);
        }
    }

    [Test]
    public async Task ExchangeCodeAsync_UsedTwice_IsRefusedTheSecondTime()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();
        await subject.GetAuthUrlAsync([PlaidAggregator.AnyBankId], ["accounts"], State, CancellationToken);
        GivenTheLinkConnected("public-1");

        _plaidApiService.ExchangePublicTokenAsync("public-1", Arg.Any<CancellationToken>())
            .Returns(new PlaidPublicTokenExchange { AccessToken = AccessToken, ItemId = "item-1" });

        await subject.ExchangeCodeAsync(State, CancellationToken);

        // Act & Assert
        await Assert.That(() => subject.ExchangeCodeAsync(State, CancellationToken))
            .Throws<HttpRequestException>();
    }

    [Test]
    public async Task ExchangeCodeAsync_ForASignInNotStarted_Throws()
    {
        // Act & Assert
        await Assert.That(() => BuildSubject().ExchangeCodeAsync("someone-elses", CancellationToken))
            .Throws<HttpRequestException>();
    }

    [Test]
    public async Task ExchangeCodeAsync_WhenNoBankWasConnected_Throws()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();
        await subject.GetAuthUrlAsync([PlaidAggregator.AnyBankId], ["accounts"], State, CancellationToken);

        _plaidApiService.GetLinkTokenAsync("link-1", Arg.Any<CancellationToken>())
            .Returns(new PlaidLinkTokenDetails { LinkSessions = [new PlaidLinkSession { FinishedAt = Now }] });

        // Act & Assert
        await Assert.That(() => subject.ExchangeCodeAsync(State, CancellationToken))
            .Throws<HttpRequestException>();
    }

    [Test]
    public async Task ExchangeCodeAsync_AfterRenewing_KeepsTheAccessToken()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();
        await subject.GetRenewalUrlAsync(AccessToken, State, CancellationToken);

        // Act
        AggregatorTokens tokens = await subject.ExchangeCodeAsync(State, CancellationToken);

        // Assert
        PlaidLinkTokenRequest request = CreatedLink();

        using (Assert.Multiple())
        {
            await Assert.That(tokens.AccessToken).IsEqualTo(AccessToken);
            await Assert.That(request.AccessToken).IsEqualTo(AccessToken);
            await Assert.That(request.Products).IsNull();
            await Assert.That(request.Transactions).IsNull();
        }

        await _plaidApiService.DidNotReceiveWithAnyArgs().ExchangePublicTokenAsync(default!, default);
    }

    [Test]
    public async Task RevokeAsync_RemovesTheItem()
    {
        // Act
        await BuildSubject().RevokeAsync(AccessToken, CancellationToken);

        // Assert
        await _plaidApiService.Received(1).RemoveItemAsync(AccessToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RefreshAsync_WhenTheBankNeedsSigningInAgain_Throws()
    {
        // Arrange
        _plaidApiService.GetItemAsync(AccessToken, Arg.Any<CancellationToken>()).Returns(new PlaidItem
        {
            ItemId = "item-1",
            Error = new PlaidError { ErrorType = "ITEM_ERROR", ErrorCode = "ITEM_LOGIN_REQUIRED" }
        });

        // Act & Assert
        await Assert.That(() => BuildSubject().RefreshAsync(AccessToken, CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task RefreshAsync_WhileTheBankCanBeRead_KeepsTheAccessToken()
    {
        // Act
        AggregatorTokens tokens = await BuildSubject().RefreshAsync(AccessToken, CancellationToken);

        // Assert
        await Assert.That(tokens.AccessToken).IsEqualTo(AccessToken);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task GetConnectionsAsync_GivesTheBankWithItsLogoAndWhenItsConsentEnds(bool consentEnds)
    {
        // Arrange
        DateTimeOffset? consentExpiration = consentEnds ? new DateTimeOffset(Now.AddDays(90)) : null;

        _plaidApiService.GetItemAsync(AccessToken, Arg.Any<CancellationToken>()).Returns(new PlaidItem
        {
            ItemId = "item-1",
            InstitutionId = "ins_1",
            ConsentExpirationTime = consentExpiration
        });

        _plaidApiService.GetInstitutionAsync("ins_1", Arg.Any<CancellationToken>()).Returns(new PlaidInstitution
        {
            InstitutionId = "ins_1",
            Name = "Example Bank",
            Logo = "iVBORw0K"
        });

        // Act
        List<AggregatorConnection> connections = await BuildSubject().GetConnectionsAsync(AccessToken,
            CancellationToken);

        // Assert
        AggregatorConnection connection = connections.Single();

        using (Assert.Multiple())
        {
            await Assert.That(connection.ProviderId).IsEqualTo("ins_1");
            await Assert.That(connection.DisplayName).IsEqualTo("Example Bank");
            await Assert.That(connection.LogoUri).IsEqualTo("data:image/png;base64,iVBORw0K");

            await Assert.That(connection.ConsentExpiresAt)
                .IsEqualTo(consentEnds ? Now.AddDays(90) : Now.AddDays(365));
        }
    }

    [Test]
    [Arguments("data:image/png;base64,AQID", new byte[] { 1, 2, 3 })]
    [Arguments("data:image/png;base64,not base64!", new byte[0])]
    [Arguments("", new byte[0])]
    [Arguments("https://logos.example.test/bank.png", new byte[0])]
    public async Task GetLogoAsync_ReadsTheLogoFromItsAddress(string logoUri, byte[] expected)
    {
        // Act
        byte[] logo = await BuildSubject().GetLogoAsync(logoUri, CancellationToken);

        // Assert
        await Assert.That(logo).IsEquivalentTo(expected);
    }

    [Test]
    public async Task GetAccountsAndCards_SplitCreditAccountsOutAsCards()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();

        // Act
        List<AggregatorAccount> accounts = await subject.GetAccountsAsync(AccessToken, CancellationToken);
        List<AggregatorCard> cards = await subject.GetCardsAsync(null!, AccessToken, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts.Select(static x => (x.ExternalId, x.AccountType)))
                .IsEquivalentTo([("checking-1", "TRANSACTION"), ("savings-1", "SAVINGS")]);

            await Assert.That(cards.Single().ExternalId).IsEqualTo("card-1");
            await Assert.That(cards.Single().AccountType).IsEqualTo("CREDIT_CARD");
            await Assert.That(cards.Single().Details.PartialNumber).IsEqualTo("1234");
            await Assert.That(accounts[0].Currency).IsEqualTo("USD");
        }

        await _plaidApiService.Received(1).GetAccountsAsync(AccessToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetBalancesAsync_GivesAnAccountsBalanceAndACardsOwedAmountNegative()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();

        // Act
        AccountBalance checking = (await subject.GetBalancesAsync(Account("checking-1"), AccessToken,
            CancellationToken)).Single();

        AccountBalance savings = (await subject.GetBalancesAsync(Account("savings-1"), AccessToken,
            CancellationToken)).Single();

        AccountBalance card = (await subject.GetBalancesAsync(Account("card-1", BankAccountKind.Card), AccessToken,
            CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(checking).IsEqualTo(new AccountBalance(90, 100, Now, null));
            await Assert.That(savings).IsEqualTo(new AccountBalance(500, 500, Now, null));
            await Assert.That(card).IsEqualTo(new AccountBalance(700, -300, Now, 1000));
        }
    }

    [Test]
    public async Task GetTransactionsAsync_TurnsPlaidsSignRoundAndKeepsThePendingForLater()
    {
        // Arrange
        _plaidApiService.GetTransactionsAsync(AccessToken, "checking-1", Arg.Any<DateOnly>(), Arg.Any<DateOnly>(),
            Arg.Any<CancellationToken>()).Returns(
        [
            Transaction("spent", 12.5m, pending: false, merchantName: "Coffee Shop"),
            Transaction("paid-in", -1000m, pending: false, category: "INCOME"),
            Transaction("moved", 50m, pending: false, category: "TRANSFER_OUT"),
            Transaction("waiting", 3m, pending: true)
        ]);

        PlaidAggregator subject = BuildSubject();
        BankAccount account = Account("checking-1");

        // Act
        List<TransactionDetails> settled = await subject.GetTransactionsAsync(account, AccessToken,
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), CancellationToken);

        List<TransactionDetails> pending = await subject.GetPendingTransactionsAsync(account, AccessToken,
            CancellationToken);

        // Assert
        TransactionDetails spent = settled.Single(static x => x.ExternalId == "spent");
        TransactionDetails paidIn = settled.Single(static x => x.ExternalId == "paid-in");

        using (Assert.Multiple())
        {
            await Assert.That(settled.Select(static x => x.ExternalId)).IsEquivalentTo(["spent", "paid-in", "moved"]);
            await Assert.That(spent.Amount).IsEqualTo(-12.5m);
            await Assert.That(spent.Type).IsEqualTo(TransactionType.Debit);
            await Assert.That(spent.Description).IsEqualTo("Coffee Shop");
            await Assert.That(spent.Metadata.MerchantName).IsEqualTo("Coffee Shop");
            await Assert.That(spent.OccurredAt).IsEqualTo(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
            await Assert.That(paidIn.Amount).IsEqualTo(1000m);
            await Assert.That(paidIn.Type).IsEqualTo(TransactionType.Credit);
            await Assert.That(paidIn.Description).IsEqualTo("Bank description");
            await Assert.That(paidIn.ProviderClassifications).IsEquivalentTo(["INCOME"]);
            await Assert.That(settled.Single(static x => x.ExternalId == "moved").LabelledAsTransfer).IsTrue();
            await Assert.That(pending.Single().ExternalId).IsEqualTo("waiting");
            await Assert.That(pending.Single().IsPending).IsTrue();
        }

        await _plaidApiService.Received(1).GetTransactionsAsync(AccessToken, "checking-1",
            new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 2), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetStandingOrdersAndDirectDebitsAsync_GiveNone()
    {
        // Arrange
        PlaidAggregator subject = BuildSubject();
        BankAccount account = Account("checking-1");

        // Act
        List<StandingOrderDetails> standingOrders = await subject.GetStandingOrdersAsync(account, AccessToken,
            CancellationToken);

        List<DirectDebitDetails> directDebits = await subject.GetDirectDebitsAsync(account, AccessToken,
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(standingOrders).IsEmpty();
            await Assert.That(directDebits).IsEmpty();
        }
    }

    private PlaidAggregator BuildSubject() => new(_plaidApiService, new PlaidConfiguration
    {
        BaseUrl = new Uri("https://plaid.example.test/"),
        ClientId = "client",
        Secret = "secret",
        AuthRedirectUrl = new Uri("https://localhost/callback"),
        Countries = ["US", "CA"]
    }, _hybridCache, new FixedTimeProvider(Now));

    private PlaidLinkTokenRequest CreatedLink() =>
        (PlaidLinkTokenRequest)_plaidApiService.ReceivedCalls()
            .Single(static x => x.GetMethodInfo().Name == nameof(IPlaidApiService.CreateLinkTokenAsync))
            .GetArguments()[0]!;

    private void GivenTheLinkConnected(string publicToken) =>
        _plaidApiService.GetLinkTokenAsync("link-1", Arg.Any<CancellationToken>()).Returns(new PlaidLinkTokenDetails
        {
            LinkSessions =
            [
                new PlaidLinkSession
                {
                    FinishedAt = Now,
                    Results = new PlaidLinkSessionResults
                    {
                        ItemAddResults = [new PlaidItemAddResult { PublicToken = publicToken }]
                    }
                }
            ]
        });

    private static BankAccount Account(string externalId, BankAccountKind kind = BankAccountKind.Account) =>
        new(Guid.NewGuid(), Guid.NewGuid(), externalId, "TRANSACTION", "Main", "USD", kind, BankAggregator.Plaid);

    private static PlaidAccount PlaidAccount(string id, string type, string subtype, decimal? available,
        decimal? current, decimal? limit = null) => new()
    {
        AccountId = id,
        Name = id,
        Mask = "1234",
        Type = type,
        Subtype = subtype,
        Balances = new PlaidBalances
        {
            Available = available,
            Current = current,
            Limit = limit,
            IsoCurrencyCode = "USD"
        }
    };

    private static PlaidTransaction Transaction(string id, decimal amount, bool pending, string? merchantName = null,
        string? category = null) => new()
    {
        TransactionId = id,
        AccountId = "checking-1",
        Amount = amount,
        IsoCurrencyCode = "USD",
        Date = new DateOnly(2026, 2, 1),
        Name = "Bank description",
        MerchantName = merchantName,
        Pending = pending,
        PersonalFinanceCategory = category is null ? null : new PlaidPersonalFinanceCategory { Primary = category }
    };
}
