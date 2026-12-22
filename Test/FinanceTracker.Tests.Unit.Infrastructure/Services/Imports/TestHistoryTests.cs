#if DEBUG
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

/// <summary>
/// The Debug page's test history, <see cref="ImportsService.CopyHistoryBackAsync"/>. Debug builds only.
/// </summary>
public class TestHistoryTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";
    private const string Bill = "STREAMING CO";

    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("shared", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-shared", "TRANSACTION", "Shared", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("joint", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-joint", "TRANSACTION", "Joint", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-theirs", "TRANSACTION", "Theirs", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("their joint", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-their-joint", "TRANSACTION", "Joint", "GBP")));

        // Seven months of a bill on each account, June to December 2026
        foreach (string account in (string[])["current", "shared", "joint", "theirs", "their joint"])
        {
            List<TransactionDetails> payments = [];

            for (int month = 6; month <= 12; month++)
            {
                payments.Add(Synced($"{account}-{month}", Bill, -50m, new DateTime(2026, month, 15, 9, 0, 0,
                    DateTimeKind.Utc)));
            }

            await Scenario.Do(s => s.TransactionScenario.WithTransactions(account, payments));
        }

        await ShareAndJoinAsync();
    }

    [Test]
    public async Task CopyHistoryBackAsync_CopiesBackTwoYearsBeforeTheFirstTransaction_CheaperFurtherBack()
    {
        // Act
        await BuildSubject(Username).CopyHistoryBackAsync(CancellationToken);

        // Assert, seven months a step, so a copy 7, 14 and 21 months back, the last cut at two years
        List<BankTransaction> copies = await CopiesAsync("current");

        using (Assert.Multiple())
        {
            await Assert.That(copies.Min(static x => x.OccurredAt)).IsEqualTo(Day(2025, 1, 15));
            await Assert.That(copies.Max(static x => x.OccurredAt)).IsEqualTo(Day(2026, 5, 15));
            await Assert.That(copies.Count).IsEqualTo(17);
            await Assert.That(AmountOn(copies, 2026, 5)).IsEqualTo(-47.67m);
            await Assert.That(AmountOn(copies, 2025, 10)).IsEqualTo(-45.33m);
            await Assert.That(AmountOn(copies, 2025, 3)).IsEqualTo(-43m);
        }
    }

    [Test]
    public async Task CopyHistoryBackAsync_Again_AddsNothing()
    {
        // Arrange
        ImportsService subject = BuildSubject(Username);
        await subject.CopyHistoryBackAsync(CancellationToken);

        // Act
        await subject.CopyHistoryBackAsync(CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(await context.TransactionImports.CountAsync(CancellationToken)).IsEqualTo(1);
            await Assert.That((await CopiesAsync("current")).Count).IsEqualTo(17);
        }
    }

    [Test]
    public async Task CopyHistoryBackAsync_AccountsAnyoneElseSees_AreLeftAlone()
    {
        // Act
        await BuildSubject(Username).CopyHistoryBackAsync(CancellationToken);

        // Assert, only the user's own unshared account has a copy, named to find on the Debug page
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        TransactionImport import = await context.TransactionImports.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(import.AccountId).IsEqualTo(Scenario.AccountMappings["current"]);
            await Assert.That(import.UserId).IsEqualTo(Scenario.UserMappings[Username]);
            await Assert.That(import.FileName).IsEqualTo(TestHistory.FileName);
            await Assert.That(await CopiesAsync("shared")).IsEmpty();
            await Assert.That(await CopiesAsync("joint")).IsEmpty();
            await Assert.That(await CopiesAsync("theirs")).IsEmpty();
            await Assert.That(await CopiesAsync("their joint")).IsEmpty();
        }
    }

    /// <summary>
    /// Links the two users, shares the user's "shared" account with the other, and joins their "joint" accounts.
    /// </summary>
    private async Task ShareAndJoinAsync()
    {
        Guid userId = Scenario.UserMappings[Username];
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        UserLink link = new(userId, Scenario.UserMappings[OtherUsername], Now);
        context.UserLinks.Add(link);

        context.Shares.Add(new Share(userId, link.Id, ShareItemType.BankAccount, Scenario.AccountMappings["shared"],
            ShareMode.ReadOnly, Now));

        context.JointAccounts.Add(new JointAccount(userId, link.Id, Scenario.AccountMappings["joint"],
            Scenario.AccountMappings["their joint"], Now));

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// The copied transactions in an account, oldest first.
    /// </summary>
    /// <param name="account">The account's scenario name.</param>
    private async Task<List<BankTransaction>> CopiesAsync(string account)
    {
        Guid accountId = Scenario.AccountMappings[account];
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankTransactions
            .Where(x => x.AccountId == accountId && x.ImportId != null)
            .OrderBy(static x => x.OccurredAt)
            .ToListAsync(CancellationToken);
    }

    /// <summary>
    /// The amount of the copy in a month.
    /// </summary>
    private static decimal AmountOn(List<BankTransaction> copies, int year, int month) =>
        copies.Single(x => x.OccurredAt.Year == year && x.OccurredAt.Month == month).Amount;

    /// <summary>
    /// The start of a day in UTC, as an imported transaction is dated where the user is.
    /// </summary>
    private static DateTime Day(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);

    private static TransactionDetails Synced(string externalId, string description, decimal amount,
        DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            ExternalId = externalId,
            Description = description,
            Amount = amount,
            OccurredAt = occurredAt,
            IsPending = false,
            Metadata = TransactionMetadata.None
        };

    private ImportsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ImportsService>.Instance,
            new AccountScope(CurrentUserFor(username)), new FixedTimeProvider(Now, TimeZoneInfo.Utc),
            Substitute.For<IRuleApplicationService>(), Substitute.For<ITransferMatchingService>(),
            Substitute.For<IBillSyncService>(), Substitute.For<IPaySyncService>(),
            Substitute.For<IPaydayAllocationSyncService>(), Substitute.For<IBalanceSnapshotService>(),
            Substitute.For<IDocumentFileStore>());
}
#endif
