using FinanceTracker.Contracts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer.Contracts;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers.TrueLayer;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OpenBanking;

/// <summary>
/// Syncing a bank authorised through more than one aggregator. It moves to another when the one syncing can't, keeps
/// its accounts and doesn't store the same transactions twice.
/// </summary>
public class OpenBankingSyncThroughAggregatorsTests : OpenBankingTestBase
{
    private const string OtherToken = "other-token";
    private const string SortCode = "12-34-56";
    private const string AccountNumber = "12345678";

    private static readonly DateTime PaidAt = DateTime.UtcNow.Date.AddDays(-2).AddHours(10);

    [Test]
    public async Task SyncConnectionAsync_SyncingConsentLapsed_SyncsThroughTheOtherAuthorisation()
    {
        // Arrange, TrueLayer's consent ended yesterday, the other's lasts
        await SeedConnectionAsync();
        await LapseTrueLayerBesideTheOtherAsync();

        OpenBankingSyncService subject = BuildSubject();

        // Act
        await subject.SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All, CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync("bank");

        using (Assert.Multiple())
        {
            await Assert.That(connection.SyncsThrough).IsEqualTo(BankAggregator.EnableBanking);
            await OtherAggregator.Received(1).GetAccountsAsync(OtherToken, CancellationToken);
            await OpenBankingApi.DidNotReceiveWithAnyArgs().GetAllAccountsAsync(default!, default);
        }
    }

    [Test]
    public async Task SyncConnectionAsync_SameAccountThroughTheOther_KeepsTheStoredAccount()
    {
        // Arrange, the account synced through TrueLayer, then TrueLayer's consent lapsed
        await SeedConnectionAsync();
        GivenProviderReturns(accounts: [NumberedAccount()]);

        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        await LapseTrueLayerBesideTheOtherAsync();
        GivenOtherAggregatorReturns(accounts: [OtherAccount()]);

        // Act
        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        // Assert, one account known by both
        BankAccount account = (await LoadAccountsAsync()).Single();

        using (Assert.Multiple())
        {
            await Assert.That(account.ExternalIdThrough(BankAggregator.TrueLayer)).IsEqualTo("tl-account");
            await Assert.That(account.ExternalIdThrough(BankAggregator.EnableBanking)).IsEqualTo("other-account");
        }
    }

    [Test]
    public async Task SyncConnectionAsync_TransactionsAlreadyStoredThroughTheOther_AreNotStoredTwice()
    {
        // Arrange, a payment synced through TrueLayer, then TrueLayer's consent lapsed
        await SeedConnectionAsync();
        ExternalOpenBankingAccountTransaction stored = new ExternalOpenBankingAccountTransactionFaker().Generate();
        stored.TransactionId = "tl-payment";
        stored.TransactionType = "DEBIT";
        stored.Amount = -12.34m;
        stored.Timestamp = PaidAt;
        GivenProviderReturns(accounts: [NumberedAccount()], transactions: [stored]);

        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        // The other gives the same payment under its own id, a minute out, and a new one
        await LapseTrueLayerBesideTheOtherAsync();

        GivenOtherAggregatorReturns(accounts: [OtherAccount()],
            transactions: [Payment("other-payment", PaidAt.AddMinutes(1)), Payment("other-new", PaidAt.AddDays(1))]);

        // Act
        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        // Assert
        List<BankTransaction> transactions = await LoadTransactionsAsync();
        BankAccount account = (await LoadAccountsAsync()).Single();

        using (Assert.Multiple())
        {
            await Assert.That(transactions.Select(static x => x.ExternalId))
                .IsEquivalentTo(["tl-payment", "other-new"]);

            await Assert.That(account.TransactionsSyncedThrough).IsEqualTo(BankAggregator.EnableBanking);
        }
    }

    [Test]
    public async Task SyncConnectionAsync_ThroughOneWithoutStandingOrders_KeepsThoseStoredAndDoesNotAsk()
    {
        // Arrange, a standing order synced through TrueLayer, then TrueLayer's consent lapsed
        await SeedConnectionAsync();

        GivenProviderReturns(accounts: [NumberedAccount()],
            standingOrders: [new ExternalOpenBankingAccountStandingOrderFaker().Generate()]);

        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        await LapseTrueLayerBesideTheOtherAsync();
        GivenOtherAggregatorReturns(accounts: [OtherAccount()]);

        // Act
        await BuildSubject().SyncConnectionAsync(Scenario.ConnectionMappings["bank"], SyncTypes.All,
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((await LoadAccountsAsync()).Single().StandingOrders.Count).IsEqualTo(1);
            await OtherAggregator.DidNotReceiveWithAnyArgs().GetStandingOrdersAsync(default!, default!, default);
            await OtherAggregator.DidNotReceiveWithAnyArgs().GetDirectDebitsAsync(default!, default!, default);
        }
    }

    /// <summary>
    /// Ends TrueLayer's consent yesterday and authorises the bank through
    /// <see cref="OpenBankingTestBase.OtherAggregator"/> for another 90 days.
    /// </summary>
    private Task<TestingScenario> LapseTrueLayerBesideTheOtherAsync() =>
        Scenario.Do(s => s.BankConnectionScenario.WithConsentExpiresAt("bank", DateTime.UtcNow.AddDays(-1)))
            .Do(s => s.BankConnectionScenario.WithAuthorisationThrough("bank", BankAggregator.EnableBanking,
                DateTime.UtcNow.AddDays(90), OtherToken));

    /// <summary>
    /// The account as TrueLayer gives it, with its sort code and number.
    /// </summary>
    private static ExternalOpenBankingAccount NumberedAccount()
    {
        ExternalOpenBankingAccount account = new ExternalOpenBankingAccountFaker().Generate();
        account.AccountId = "tl-account";
        account.AccountNumber = new ExternalOpenBankingAccountNumber { SortCode = SortCode, Number = AccountNumber };

        return account;
    }

    /// <summary>
    /// The same account as the other aggregator gives it, under its own id.
    /// </summary>
    private static AggregatorAccount OtherAccount() =>
        new("other-account", "TRANSACTION", "Current", "GBP",
            AccountIdentifier.Create(SortCode, AccountNumber, null));

    /// <summary>
    /// A booked payment of 12.34 out, as the other aggregator gives it.
    /// </summary>
    private static TransactionDetails Payment(string externalId, DateTime occurredAt) =>
        new(externalId, "Coffee", TransactionType.Debit, "PURCHASE", -12.34m, "GBP", occurredAt, false, [],
            TransactionMetadata.None, false);

    private OpenBankingSyncService BuildSubject()
    {
        IBankAggregators bankAggregators = BankAggregators;

        AccountSnapshotFetcher accountSnapshotFetcher =
            new(bankAggregators, NullLogger<AccountSnapshotFetcher>.Instance);

        AccountSnapshotWriter accountSnapshotWriter = new(NullLogger<AccountSnapshotWriter>.Instance);

        return new OpenBankingSyncService(CurrentUserFor(Username), DbContextFactory, bankAggregators,
            NullLogger<OpenBankingSyncService>.Instance, TimeProvider.System, accountSnapshotFetcher,
            accountSnapshotWriter, TestMetrics.Unobserved);
    }
}
