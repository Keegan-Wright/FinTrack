using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer.Contracts;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OpenBanking;

/// <summary>
/// Pausing and removing bank connections through <see cref="OpenBankingService"/>.
/// </summary>
public class OpenBankingConnectionChangesTests : OpenBankingTestBase
{
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    private readonly IOpenBankingSyncScheduler _openBankingSyncScheduler = Substitute.For<IOpenBankingSyncScheduler>();
    private readonly IDocumentFileStore _documentFileStore = Substitute.For<IDocumentFileStore>();
    private readonly ITransferMatchingService _transferMatchingService = Substitute.For<ITransferMatchingService>();
    private readonly IBillSyncService _billSyncService = Substitute.For<IBillSyncService>();
    private readonly IPaySyncService _paySyncService = Substitute.For<IPaySyncService>();

    private readonly IPaydayAllocationSyncService _paydayAllocationSyncService =
        Substitute.For<IPaydayAllocationSyncService>();

    private readonly HybridCache _hybridCache = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider()
        .GetRequiredService<HybridCache>();

    [Test]
    public async Task ChangeSyncAsync_Paused_KeepsItsDataAndSaysSo()
    {
        // Arrange
        await SeedConnectionAsync();
        OpenBankingService subject = BuildSubject();

        // Act
        await subject.ChangeSyncAsync(Scenario.ConnectionMappings["bank"], new ChangeConnectionSync { Paused = true },
            CancellationToken);

        // Assert
        BankConnectionSummary summary = await subject.GetConnectionsAsync(CancellationToken).SingleAsync(
            CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(summary.SyncPaused).IsTrue();
            await _openBankingSyncScheduler.DidNotReceiveWithAnyArgs().ScheduleUserSyncAsync(default, default);
        }
    }

    [Test]
    public async Task ChangeSyncAsync_Resumed_SyncsStraightAway()
    {
        // Arrange
        await SeedConnectionAsync();
        OpenBankingService subject = BuildSubject();
        Guid connectionId = Scenario.ConnectionMappings["bank"];
        await subject.ChangeSyncAsync(connectionId, new ChangeConnectionSync { Paused = true }, CancellationToken);

        // Act
        await subject.ChangeSyncAsync(connectionId, new ChangeConnectionSync { Paused = false }, CancellationToken);

        // Assert
        BankConnection connection = await LoadConnectionAsync(connectionId);

        using (Assert.Multiple())
        {
            await Assert.That(connection.SyncPaused).IsFalse();

            await _openBankingSyncScheduler.Received(1).ScheduleUserSyncAsync(Scenario.UserMappings[Username],
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task ChangeSyncAsync_AnotherUsersConnection_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("theirs", OtherUsername));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSubject().ChangeSyncAsync(
            Scenario.ConnectionMappings["theirs"], new ChangeConnectionSync { Paused = true }, CancellationToken));
    }

    [Test]
    public async Task RemoveConnectionAsync_DeletesItsAccountsTransactionsDocumentFilesAndAllocation()
    {
        // Arrange
        await SeedConnectionAsync()
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "main"));

        Guid documentId = await AttachDocumentAsync("coffee");
        GivenTrueLayerRevokes();

        await using (FinanceTrackerContext seed = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            seed.PaydayAllocations.Add(new PaydayAllocation(Scenario.UserMappings[Username],
                Scenario.AccountMappings["main"], AllocationBasis.Pay, null));

            await seed.SaveChangesAsync(CancellationToken);
        }

        // Act
        BankConnectionRemoved removed = await BuildSubject().RemoveConnectionAsync(
            Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(removed.NotStopped).IsEmpty();
            await Assert.That(await context.BankConnections.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.BankAccounts.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.BankTransactions.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.Documents.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.PaydayAllocations.CountAsync(CancellationToken)).IsEqualTo(0);
            _documentFileStore.Received(1).Delete(documentId);
        }
    }

    [Test]
    public async Task RemoveConnectionAsync_TellsTrueLayerWithAFreshAccessToken()
    {
        // Arrange
        await SeedConnectionAsync();
        GivenTrueLayerRevokes();

        // Act
        await BuildSubject().RemoveConnectionAsync(Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        await OpenBankingApi.Received(1).DeleteConnectionAsync("fresh-token", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RemoveConnectionAsync_AServiceRefuses_RemovesItAllTheSameAndNamesTheService()
    {
        // Arrange
        await SeedConnectionAsync();

        OpenBankingApi.GetAccessTokenByRefreshTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("refused"));

        // Act
        BankConnectionRemoved removed = await BuildSubject().RemoveConnectionAsync(
            Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(removed.NotStopped).IsEquivalentTo([OpenBankingAggregator.TrueLayer]);
            await Assert.That(await context.BankConnections.CountAsync(CancellationToken)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task RemoveConnectionAsync_ClearsWhatPointsAtItsAccountsAndTransactions()
    {
        // Arrange
        await SeedConnectionAsync()
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("lent", "main",
                new TransactionDetailsFaker().Generate() with { Type = TransactionType.Debit, Amount = -10m }))
            .Do(s => s.TransactionScenario.WithTransaction("settled", "main"))
            .Do(s => s.TransactionScenario.WithTransaction("dismissed", "main"))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username));

        Guid userId = Scenario.UserMappings[Username];
        Guid accountId = Scenario.AccountMappings["main"];
        Guid keptAccountId = Guid.NewGuid();
        GivenTrueLayerRevokes();

        await using (FinanceTrackerContext seed = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankTransaction lent = await seed.BankTransactions.SingleAsync(
                x => x.Id == Scenario.TransactionMappings["lent"], CancellationToken);

            SavingsGoal goal = new(userId, "Holiday", 0m, 50m, 1000m, null);
            goal.TrackAccount(accountId);
            UserLink link = new(userId, Scenario.UserMappings[OtherUsername], DateTime.UtcNow);

            seed.AddRange(
                new PaydayAllocation(userId, keptAccountId, AllocationBasis.MovedIn, null, accountId),
                goal,
                link,
                new Share(userId, link.Id, ShareItemType.BankAccount, accountId, ShareMode.ReadOnly,
                    DateTime.UtcNow),
                new ExpectedMoney(userId, lent, new DateOnly(2026, 1, 2), 10m, null, new DateOnly(2026, 2, 2)),
                new Settlement(userId, Scenario.HouseholdMemberMappings["partner"], SettlementDirection.TheyPaid, 20m,
                    new DateOnly(2026, 1, 3),
                    Scenario.TransactionMappings["settled"], null, false),
                new DismissedSettlementPayment(userId, Scenario.TransactionMappings["dismissed"]));

            await seed.SaveChangesAsync(CancellationToken);
        }

        // Act
        await BuildSubject().RemoveConnectionAsync(Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        PaydayAllocation kept = await context.PaydayAllocations.SingleAsync(CancellationToken);
        SavingsGoal trackedGoal = await context.SavingsGoals.SingleAsync(CancellationToken);
        Settlement settlement = await context.Settlements.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(kept.AccountId).IsEqualTo(keptAccountId);
            await Assert.That(kept.FromAccountId).IsNull();
            await Assert.That(kept.Basis).IsEqualTo(AllocationBasis.AllMoneyIn);
            await Assert.That(trackedGoal.AccountId).IsNull();
            await Assert.That(trackedGoal.Source).IsEqualTo(SavingsGoalSource.Manual);
            await Assert.That(await context.Shares.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.ExpectedMoney.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(settlement.TransactionId).IsNull();
            await Assert.That(await context.DismissedSettlementPayments.CountAsync(CancellationToken)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task RemoveConnectionAsync_TheRestMovedOnToItsAccount_PaysFromTheSharedAccountAgain()
    {
        // Arrange
        await SeedConnectionAsync().Do(s => s.BankAccountScenario.WithAccount("main", "bank"));
        GivenTrueLayerRevokes();

        await using (FinanceTrackerContext seed = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            seed.PaydayAllocations.Add(new PaydayAllocation(Scenario.UserMappings[Username], Guid.NewGuid(),
                PotSharing.KeepSome, [new AllocationPayer(Guid.NewGuid(), AccountId: null, 0m)],
                Scenario.AccountMappings["main"]));

            await seed.SaveChangesAsync(CancellationToken);
        }

        // Act
        await BuildSubject().RemoveConnectionAsync(Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        PaydayAllocation kept = await context.PaydayAllocations.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(kept.Basis).IsEqualTo(AllocationBasis.HouseholdPay);
            await Assert.That(kept.RestAccountId).IsNull();
        }
    }

    [Test]
    public async Task RemoveConnectionAsync_BringsBillsPayAndThePaydayAllocationUpToDate()
    {
        // Arrange
        await SeedConnectionAsync();
        GivenTrueLayerRevokes();

        // Act
        await BuildSubject().RemoveConnectionAsync(Scenario.ConnectionMappings["bank"], CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await _billSyncService.Received(1).SyncAsync(Arg.Any<CancellationToken>());
            await _paySyncService.Received(1).SyncAsync(Arg.Any<CancellationToken>());
            await _paydayAllocationSyncService.Received(1).RefreshAsync(Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task RemoveConnectionAsync_AnotherUsersConnection_ThrowsAndLeavesIt()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("theirs", OtherUsername))
            .Do(s => s.BankConnectionScenario.WithAccessToken("theirs"));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSubject().RemoveConnectionAsync(
            Scenario.ConnectionMappings["theirs"], CancellationToken));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.BankConnections.CountAsync(CancellationToken)).IsEqualTo(1);
        await OpenBankingApi.DidNotReceiveWithAnyArgs().DeleteConnectionAsync(default!, default);
    }

    /// <summary>
    /// Has TrueLayer give a fresh access token for any refresh token, and accept removing the connection.
    /// </summary>
    private void GivenTrueLayerRevokes() =>
        OpenBankingApi.GetAccessTokenByRefreshTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ExternalOpenBankingAccessResponse { AccessToken = "fresh-token", RefreshToken = "refresh" });

    /// <summary>
    /// Attaches a document to the transaction, giving its id.
    /// </summary>
    private async Task<Guid> AttachDocumentAsync(string transactionName)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction transaction = await context.BankTransactions.SingleAsync(
            x => x.Id == Scenario.TransactionMappings[transactionName], CancellationToken);

        Document document = Document.Attach(transaction.UserId, transaction, 0, DocumentKind.Receipt, "receipt.pdf",
            Pdf);

        context.Documents.Add(document);
        await context.SaveChangesAsync(CancellationToken);

        return document.Id;
    }

    private async Task<BankConnection> LoadConnectionAsync(Guid connectionId)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankConnections.SingleAsync(x => x.Id == connectionId, CancellationToken);
    }

    private OpenBankingService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, BankAggregators, NullLogger<OpenBankingService>.Instance,
            TimeProvider.System, _hybridCache, _openBankingSyncScheduler, _documentFileStore,
            _transferMatchingService, _billSyncService, _paySyncService, _paydayAllocationSyncService);
}
