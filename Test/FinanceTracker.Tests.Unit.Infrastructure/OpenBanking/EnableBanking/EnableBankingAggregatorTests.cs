using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;
using FinanceTracker.Tests.Unit.Shared;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.EnableBanking;

public class EnableBankingAggregatorTests : UnitTestBase
{
    private const string SessionId = "session-1";

    private static readonly DateTime Now = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private static readonly EnableBankingBankReference Bank = new() { Name = "Example Bank", Country = "FI" };

    private readonly IEnableBankingApiService _enableBankingApiService = Substitute.For<IEnableBankingApiService>();

    [Before(Test)]
    public void GivenTheBankAndASession()
    {
        _enableBankingApiService.GetBanksAsync("FI", Arg.Any<CancellationToken>()).Returns(
        [
            new EnableBankingBank
            {
                Name = "Example Bank",
                Country = "FI",
                Logo = "https://logos.example.test/bank.png",
                MaximumConsentValidity = (int)TimeSpan.FromDays(180).TotalSeconds
            }
        ]);

        _enableBankingApiService.StartAuthorisationAsync(Arg.Any<EnableBankingAuthorisationRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(new EnableBankingAuthorisation { Url = "https://bank.example.test/consent" });

        _enableBankingApiService.GetSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session());
    }

    [Test]
    public async Task IsConfigured_FollowsItsSettings()
    {
        // Arrange
        EnableBankingAggregator configured = BuildSubject();

        EnableBankingAggregator notConfigured = new(_enableBankingApiService, new EnableBankingConfiguration(),
            new FixedTimeProvider(Now));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(configured.IsConfigured).IsTrue();
            await Assert.That(notConfigured.IsConfigured).IsFalse();
        }
    }

    [Test]
    public async Task GetAuthUrlAsync_StartsAConsentAsLongAsTheBankAllows()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act
        string url = await subject.GetAuthUrlAsync(["FI:Example Bank"], ["accounts"], "sign-in-state",
            CancellationToken);

        // Assert
        EnableBankingAuthorisationRequest request = StartedAuthorisation();

        using (Assert.Multiple())
        {
            await Assert.That(url).IsEqualTo("https://bank.example.test/consent");
            await Assert.That(request.Aspsp).IsEqualTo(Bank);

            await Assert.That(request.Access.ValidUntil)
                .IsEqualTo(new DateTimeOffset(Now.AddDays(180).AddMinutes(-5)));

            await Assert.That(request.Access.Balances).IsTrue();
            await Assert.That(request.Access.Transactions).IsTrue();
            await Assert.That(request.RedirectUrl).IsEqualTo(new Uri("https://localhost/callback"));
            await Assert.That(request.PsuType).IsEqualTo("personal");
            await Assert.That(request.State).IsEqualTo("sign-in-state");
        }
    }

    [Test]
    public async Task GetAuthUrlAsync_BankNotListed_AsksFor90Days()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act
        await subject.GetAuthUrlAsync(["FI:Unlisted Bank"], ["accounts"], "state", CancellationToken);

        // Assert
        await Assert.That(StartedAuthorisation().Access.ValidUntil).IsEqualTo(new DateTimeOffset(Now.AddDays(90)));
    }

    [Test]
    public async Task GetAuthUrlAsync_MoreThanOneBank_Throws()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            subject.GetAuthUrlAsync(["FI:Example Bank", "FI:Other Bank"], ["accounts"], "state", CancellationToken));
    }

    [Test]
    public async Task ExchangeCodeAsync_TheSessionIsBothTokensUntilTheConsentEnds()
    {
        // Arrange
        _enableBankingApiService.AuthoriseSessionAsync("code", Arg.Any<CancellationToken>()).Returns(
            new EnableBankingSession
            {
                SessionId = SessionId,
                Aspsp = Bank,
                Access = new EnableBankingAccess { ValidUntil = Now.AddDays(10) }
            });

        EnableBankingAggregator subject = BuildSubject();

        // Act
        AggregatorTokens tokens = await subject.ExchangeCodeAsync("code", CancellationToken);

        // Assert
        await Assert.That(tokens).IsEqualTo(new AggregatorTokens(SessionId, SessionId,
            (int)TimeSpan.FromDays(10).TotalSeconds));
    }

    [Test]
    public async Task RevokeAsync_DeletesTheSession()
    {
        // Act
        await BuildSubject().RevokeAsync(SessionId, CancellationToken);

        // Assert
        await _enableBankingApiService.Received(1).DeleteSessionAsync(SessionId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RefreshAsync_SessionNoLongerAuthorised_Throws()
    {
        // Arrange
        _enableBankingApiService.GetSessionAsync(SessionId, Arg.Any<CancellationToken>())
            .Returns(Session() with { Status = "EXPIRED" });

        EnableBankingAggregator subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => subject.RefreshAsync(SessionId, CancellationToken));
    }

    [Test]
    public async Task GetRenewalUrlAsync_StartsAConsentAtTheSessionsBank()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act
        string url = await subject.GetRenewalUrlAsync(SessionId, "renewal-state", CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(url).IsEqualTo("https://bank.example.test/consent");
            await Assert.That(StartedAuthorisation().Aspsp).IsEqualTo(Bank);
            await Assert.That(StartedAuthorisation().State).IsEqualTo("renewal-state");
        }
    }

    [Test]
    public async Task GetConnectionsAsync_IsTheSessionsBankWithItsLogoAndConsent()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<AggregatorConnection> connections = await subject.GetConnectionsAsync(SessionId, CancellationToken);

        // Assert
        AggregatorConnection connection = connections.Single();

        using (Assert.Multiple())
        {
            await Assert.That(connection.ProviderId).IsEqualTo("FI:Example Bank");
            await Assert.That(connection.DisplayName).IsEqualTo("Example Bank");
            await Assert.That(connection.LogoUri).IsEqualTo("https://logos.example.test/bank.png");
            await Assert.That(connection.ConsentExpiresAt).IsEqualTo(Now.AddDays(100));
        }
    }

    [Test]
    [Arguments("Bills", "Girokonto", "A Holder", "Bills")]
    [Arguments(null, "Girokonto", "A Holder", "Girokonto")]
    [Arguments(null, null, "A Holder", "A Holder")]
    [Arguments(null, null, null, "Account")]
    public async Task GetAccountsAsync_NamesAnAccountByItsDescriptionThenProductBeforeItsHolder(string? details,
        string? product, string? holder, string expected)
    {
        // Arrange
        GivenAccountDetails("uid-1", new EnableBankingAccount
        {
            Uid = "uid-1",
            IdentificationHash = "hash-1",
            Details = details,
            Product = product,
            Name = holder,
            CashAccountType = "CACC",
            Currency = "EUR"
        });

        GivenAccountDetails("uid-2", new EnableBankingAccount
        {
            Uid = "uid-2",
            IdentificationHash = "hash-2",
            CashAccountType = "CARD",
            Currency = "EUR"
        });

        GivenAccountDetails("uid-3", new EnableBankingAccount
        {
            Uid = "uid-3",
            IdentificationHash = "hash-3",
            CashAccountType = "CARD",
            Currency = "EUR"
        });

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<AggregatorAccount> accounts = await subject.GetAccountsAsync(SessionId, CancellationToken);

        // Assert
        await Assert.That(accounts.Single().DisplayName).IsEqualTo(expected);
    }

    [Test]
    public async Task GetAccountsAsync_KnowsAccountsByTheirLastingHashAndLeavesOutCards()
    {
        // Arrange
        GivenAccountDetails("uid-1", new EnableBankingAccount
        {
            Uid = "uid-1",
            IdentificationHash = "hash-1",
            AccountId = new EnableBankingAccountIdentification { Iban = "GB33 BUKB 2020 1555 5555 55" },
            Product = "Everyday",
            CashAccountType = "CACC",
            Currency = "GBP"
        });

        GivenAccountDetails("uid-2", new EnableBankingAccount
        {
            Uid = "uid-2",
            IdentificationHash = "hash-2",
            Name = "Rainy day",
            CashAccountType = "SVGS",
            Currency = "GBP"
        });

        GivenAccountDetails("uid-3", new EnableBankingAccount
        {
            Uid = "uid-3",
            IdentificationHash = "hash-3",
            CashAccountType = "CARD",
            Currency = "GBP"
        });

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<AggregatorAccount> accounts = await subject.GetAccountsAsync(SessionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts.Select(static x => x.ExternalId)).IsEquivalentTo(["hash-1", "hash-2"]);
            await Assert.That(accounts[0].AccountType).IsEqualTo("TRANSACTION");
            await Assert.That(accounts[0].DisplayName).IsEqualTo("Everyday");
            await Assert.That(accounts[0].Identifier!.SortCode).IsEqualTo("202015");
            await Assert.That(accounts[0].Identifier!.Number).IsEqualTo("55555555");
            await Assert.That(accounts[1].AccountType).IsEqualTo("SAVINGS");
            await Assert.That(accounts[1].Identifier).IsNull();
        }
    }

    [Test]
    public async Task GetBalancesAsync_TakesTheBookedBalanceAndWhatCanBeSpent()
    {
        // Arrange
        _enableBankingApiService.GetBalancesAsync("uid-1", Arg.Any<CancellationToken>()).Returns(
        [
            Balance("ITAV", 80m, new DateTimeOffset(Now.AddHours(-1))),
            Balance("CLBD", 100m, new DateTimeOffset(Now.AddHours(-2)))
        ]);

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<AccountBalance> balances = await subject.GetBalancesAsync(Account(), SessionId, CancellationToken);

        // Assert
        await Assert.That(balances.Single()).IsEqualTo(new AccountBalance(80m, 100m, Now.AddHours(-2)));
    }

    [Test]
    public async Task GetBalancesAsync_AccountNotInTheSession_Throws()
    {
        // Arrange
        BankAccount account = new(Guid.NewGuid(), Guid.NewGuid(), "hash-gone", "TRANSACTION", "Gone", "GBP",
            BankAccountKind.Account, BankAggregator.EnableBanking);

        EnableBankingAggregator subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.GetBalancesAsync(account, SessionId, CancellationToken));
    }

    [Test]
    public async Task GetTransactionsAsync_SignsAmountsByTheirIndicator()
    {
        // Arrange
        GivenTransactions(
            Transaction("ref-out", "DBIT", 12.50m, status: "BOOK", payee: "Example Shop"),
            Transaction("ref-in", "CRDT", -1000m, status: "BOOK", payer: "Example Employer"));

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<TransactionDetails> transactions =
            await subject.GetTransactionsAsync(Account(), SessionId, Now.AddDays(-7), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transactions[0].ExternalId).IsEqualTo("ref-out");
            await Assert.That(transactions[0].Amount).IsEqualTo(-12.50m);
            await Assert.That(transactions[0].Type).IsEqualTo(TransactionType.Debit);
            await Assert.That(transactions[0].Metadata.CounterPartyPreferredName).IsEqualTo("Example Shop");
            await Assert.That(transactions[1].Amount).IsEqualTo(1000m);
            await Assert.That(transactions[1].Type).IsEqualTo(TransactionType.Credit);
            await Assert.That(transactions[1].Metadata.CounterPartyPreferredName).IsEqualTo("Example Employer");

            await Assert.That(transactions[1].OccurredAt).IsEqualTo(new DateTime(2026, 3, 1, 0, 0, 0,
                DateTimeKind.Utc));
        }
    }

    [Test]
    public async Task GetTransactionsAsync_FromADay_AsksFromThatDay()
    {
        // Arrange
        GivenTransactions();
        EnableBankingAggregator subject = BuildSubject();

        // Act
        await subject.GetTransactionsAsync(Account(), SessionId, new DateTime(2026, 2, 20, 18, 30, 0,
            DateTimeKind.Utc), CancellationToken);

        // Assert
        await _enableBankingApiService.Received(1)
            .GetTransactionsAsync("uid-1", new DateOnly(2026, 2, 20), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetPendingTransactionsAsync_AfterTheSettledOnes_UsesWhatCameWithThem()
    {
        // Arrange
        GivenTransactions(
            Transaction("ref-booked", "DBIT", 5m, status: "BOOK"),
            Transaction("ref-pending", "DBIT", 7m, status: "PDNG"),
            Transaction("ref-held", "DBIT", 9m, status: "HOLD"),
            Transaction("ref-rejected", "DBIT", 11m, status: "RJCT"));

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<TransactionDetails> booked =
            await subject.GetTransactionsAsync(Account(), SessionId, Now.AddDays(-7), CancellationToken);

        List<TransactionDetails> pending =
            await subject.GetPendingTransactionsAsync(Account(), SessionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(booked.Select(static x => x.ExternalId)).IsEquivalentTo(["ref-booked"]);
            await Assert.That(pending.Select(static x => x.ExternalId)).IsEquivalentTo(["ref-pending", "ref-held"]);
            await Assert.That(pending.All(static x => x.IsPending)).IsTrue();

            await _enableBankingApiService.Received(1).GetTransactionsAsync("uid-1", Arg.Any<DateOnly?>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task GetPendingTransactionsAsync_OnItsOwn_AsksForTheLastMonth()
    {
        // Arrange
        GivenTransactions(Transaction("ref-pending", "DBIT", 7m, status: "PDNG"));
        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<TransactionDetails> pending =
            await subject.GetPendingTransactionsAsync(Account(), SessionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pending.Single().ExternalId).IsEqualTo("ref-pending");

            await _enableBankingApiService.Received(1).GetTransactionsAsync("uid-1",
                DateOnly.FromDateTime(Now.AddDays(-30)), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task GetTransactionsAsync_NoReference_MakesASteadyIdAndNumbersTwoAlike()
    {
        // Arrange, a bank without references, and two coffees for the same amount on the same day
        GivenTransactions(
            Transaction(null, "DBIT", 3m, status: "BOOK", payee: "Example Cafe"),
            Transaction(null, "DBIT", 3m, status: "BOOK", payee: "Example Cafe"),
            Transaction(null, "DBIT", 4m, status: "BOOK", payee: "Example Cafe"));

        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<TransactionDetails> first =
            await subject.GetTransactionsAsync(Account(), SessionId, Now.AddDays(-7), CancellationToken);

        List<TransactionDetails> again =
            await subject.GetTransactionsAsync(Account(), SessionId, Now.AddDays(-7), CancellationToken);

        // Assert
        List<string> ids = [.. first.Select(static x => x.ExternalId)];

        using (Assert.Multiple())
        {
            await Assert.That(ids.Distinct().Count()).IsEqualTo(3);
            await Assert.That(ids[0]).StartsWith("eb-");
            await Assert.That(ids[1]).IsEqualTo($"{ids[0]}#2");
            await Assert.That(again.Select(static x => x.ExternalId)).IsEquivalentTo(ids);
        }
    }

    [Test]
    public async Task GetStandingOrdersAndDirectDebitsAsync_AreNone()
    {
        // Arrange
        EnableBankingAggregator subject = BuildSubject();

        // Act
        List<StandingOrderDetails> standingOrders =
            await subject.GetStandingOrdersAsync(Account(), SessionId, CancellationToken);

        List<DirectDebitDetails> directDebits =
            await subject.GetDirectDebitsAsync(Account(), SessionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(standingOrders).IsEmpty();
            await Assert.That(directDebits).IsEmpty();
        }
    }

    private EnableBankingAggregator BuildSubject() => new(_enableBankingApiService, new EnableBankingConfiguration
    {
        ApplicationId = "application",
        PrivateKeyPem = "key",
        AuthRedirectUrl = new Uri("https://localhost/callback")
    }, new FixedTimeProvider(Now));

    private EnableBankingAuthorisationRequest StartedAuthorisation() =>
        (EnableBankingAuthorisationRequest)_enableBankingApiService.ReceivedCalls()
            .Single(static x => x.GetMethodInfo().Name == nameof(IEnableBankingApiService.StartAuthorisationAsync))
            .GetArguments()[0]!;

    private void GivenAccountDetails(string accountUid, EnableBankingAccount account) =>
        _enableBankingApiService.GetAccountDetailsAsync(accountUid, Arg.Any<CancellationToken>()).Returns(account);

    private void GivenTransactions(params EnableBankingTransaction[] transactions) =>
        _enableBankingApiService.GetTransactionsAsync("uid-1", Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(_ => [.. transactions]);

    private static EnableBankingSessionStatus Session() => new()
    {
        Status = "AUTHORIZED",
        Aspsp = Bank,
        Access = new EnableBankingAccess { ValidUntil = Now.AddDays(100) },
        AccountsData =
        [
            new EnableBankingSessionAccount { Uid = "uid-1", IdentificationHash = "hash-1" },
            new EnableBankingSessionAccount { Uid = "uid-2", IdentificationHash = "hash-2" },
            new EnableBankingSessionAccount { Uid = "uid-3", IdentificationHash = "hash-3" }
        ]
    };

    private static BankAccount Account() => new(Guid.NewGuid(), Guid.NewGuid(), "hash-1", "TRANSACTION", "Main",
        "GBP", BankAccountKind.Account, BankAggregator.EnableBanking);

    private static EnableBankingBalance Balance(string type, decimal amount, DateTimeOffset changedAt) => new()
    {
        BalanceType = type,
        BalanceAmount = new EnableBankingAmount { Currency = "GBP", Amount = amount },
        LastChangeDateTime = changedAt
    };

    private static EnableBankingTransaction Transaction(string? reference, string indicator, decimal amount,
        string status, string? payee = null, string? payer = null) => new()
    {
        EntryReference = reference,
        CreditDebitIndicator = indicator,
        TransactionAmount = new EnableBankingAmount { Currency = "GBP", Amount = amount },
        Status = status,
        Creditor = payee is null ? null : new EnableBankingParty { Name = payee },
        Debtor = payer is null ? null : new EnableBankingParty { Name = payer },
        BookingDate = new DateOnly(2026, 3, 1)
    };
}
