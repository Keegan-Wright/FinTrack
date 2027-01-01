using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using AllocationAmount = FinanceTracker.Contracts.PaydayAllocations.AllocationAmount;
using AllocationBasis = FinanceTracker.Contracts.PaydayAllocations.AllocationBasis;
using AllocationDestination = FinanceTracker.Contracts.PaydayAllocations.AllocationDestination;
using AllocationLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using AllocationLineProgress = FinanceTracker.Contracts.PaydayAllocations.AllocationLineProgress;
using PotSharing = FinanceTracker.Contracts.PaydayAllocations.PotSharing;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

/// <summary>
/// A payday allocation for the household's pay. Alex is paid 3,000 into main and keeps 550, Sam 2,000 into an account
/// that isn't connected and keeps nothing. 1,000 of bills are due from the shared account, 200 from the card and 480
/// from main, and 400 goes to the saver.
/// </summary>
public class HouseholdPaydayTests : InfrastructureTestBase
{
    private const string Alex = "primary";
    private const string Sam = "sam";
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly IBillsService _billsService = Substitute.For<IBillsService>();

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Alex))
            .Do(s => s.UserScenario.WithUser(Sam))
            .Do(s => s.HouseholdMemberScenario.WithSelf("alex", Alex, ownIncome: 3_000m))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("sam", Alex, userId =>
            {
                HouseholdMember member = new(userId, "Sam", "Example", 2_000m);
                member.LinkToUser(Scenario.UserMappings[Sam], "Sam", "Example");

                return member;
            }))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("shared", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("saver", "bank"));

        _billsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), true, Arg.Any<CancellationToken>())
            .Returns(new BillMonthOverview { Bills = [Due("shared", 1_000m), Due("card", 200m), Due("main", 480m)] });
    }

    [Test]
    public async Task SaveAllocationAsync_SaysWhoPaysInAndWhereItGoes()
    {
        // Act
        YourPaydayAllocation saved = await SaveAsync();
        YourPaydayAllocation read = await Subject(Alex).GetAllocationAsync(CancellationToken);

        // Assert
        AllocatedPayday payday = read.Payday!;
        PaydayPerson alex = payday.People.Single(static x => x.IsYou);
        PaydayPerson sam = payday.People.Single(static x => !x.IsYou);

        using (Assert.Multiple())
        {
            await Assert.That(saved.Payers.Count).IsEqualTo(2);
            await Assert.That(read.Sharing).IsEqualTo(PotSharing.KeepSome);
            await Assert.That((alex.PaysIn, alex.Keeps, alex.OwnBills)).IsEqualTo((2_450m, 550m, 480m));
            await Assert.That((sam.PaysIn, sam.Keeps, sam.OwnBills)).IsEqualTo((2_000m, 0m, 0m));
            await Assert.That(payday.Amount).IsEqualTo(4_450m);
            await Assert.That(payday.Left).IsEqualTo(2_850m);
            await Assert.That(payday.Lines[0].Asked).IsEqualTo(1_200m);
            await Assert.That(Transfer(payday, "saver").Amount).IsEqualTo(400m);
            await Assert.That(Transfer(payday, "card").Amount).IsEqualTo(200m);
            await Assert.That(Transfer(payday, "saver").ToBankName).IsNotEmpty();
            await Assert.That(Transfer(payday, "saver").For.Single().Name).IsEqualTo("Rainy day");
        }
    }

    [Test]
    public async Task GetAllocationAsync_ATransferMatchedBetweenTheTwoAccounts_TicksItAndItsLine()
    {
        // Arrange
        await SaveAsync();
        await MovedToSaverAsync(400m);

        // Act
        YourPaydayAllocation allocation = await Subject(Alex).GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Transfer(allocation.Payday!, "saver").Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(allocation.Payday!.Lines[1].Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(allocation.Payday.IsDone).IsFalse();
        }
    }

    [Test]
    public async Task GetAllocationAsync_MovingTheRestOn_PaysTheLinesFromTheOtherAccount()
    {
        // Arrange, the saver is paid from the card, where the rest moves on to
        await SaveAsync(restAccount: "card");
        await MovedToSaverAsync(400m, from: "card");

        // Act
        YourPaydayAllocation allocation = await Subject(Alex).GetAllocationAsync(CancellationToken);

        // Assert, the shared account keeps its 1,000 of bills
        AllocatedPayday payday = allocation.Payday!;
        PaydayTransfer movesOn = payday.Transfers.Single(static x => x.Kind == PaydayTransferKind.MoveOn);

        using (Assert.Multiple())
        {
            await Assert.That(allocation.RestAccountId).IsEqualTo(Scenario.AccountMappings["card"]);
            await Assert.That(allocation.RestAccountName).IsNotEmpty();
            await Assert.That(movesOn.Amount).IsEqualTo(3_450m);
            await Assert.That(movesOn.ToAccountId).IsEqualTo(Scenario.AccountMappings["card"]);
            await Assert.That(Transfer(payday, "saver").FromAccountId).IsEqualTo(Scenario.AccountMappings["card"]);
            await Assert.That(Transfer(payday, "saver").Progress).IsEqualTo(AllocationLineProgress.Seen);
        }
    }

    [Test]
    public async Task GetAllocationAsync_PaidEarly_CountsMoneyMovedSinceButNotTwice()
    {
        // Arrange, due on 31 Dec and paid on the 10th. What was moved on the 2nd was for the payday before
        await PaidEarlyAsync();
        await MovedToSaverAsync(400m, on: new DateOnly(2026, 12, 2));
        await SaveAsync(now: new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));
        DateTime newYear = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        // Act
        YourPaydayAllocation before = await Subject(Alex, newYear).GetAllocationAsync(CancellationToken);
        await MovedToSaverAsync(400m, on: new DateOnly(2026, 12, 12), name: "early");
        YourPaydayAllocation after = await Subject(Alex, newYear).GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(before.Payday!.PayDay).IsEqualTo(new DateOnly(2026, 12, 31));
            await Assert.That(Transfer(before.Payday, "saver").Progress).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(Transfer(after.Payday!, "saver").Progress).IsEqualTo(AllocationLineProgress.Seen);
        }
    }

    [Test]
    public async Task GetAllocationAsync_ListsTheBillsFromEachPersonsOwnAccount()
    {
        // Act
        YourPaydayAllocation allocation = await SaveAsync();

        // Assert
        PaydayPerson alex = allocation.Payday!.People.Single(static x => x.IsYou);

        using (Assert.Multiple())
        {
            await Assert.That(alex.PayAccountName).IsNotEmpty();
            await Assert.That(alex.OwnBillsDue.Single().Name).IsEqualTo("main");
            await Assert.That(alex.OwnBillsDue[0].Amount).IsEqualTo(480m);
            await Assert.That(alex.OwnBillsDue[0].Due).IsEqualTo(new DateOnly(2026, 11, 20));
        }
    }

    [Test]
    public async Task TickTransferAsync_ByHand_TicksItsLinesAndIsKept()
    {
        // Arrange
        await SaveAsync();
        Guid saver = Scenario.AccountMappings["saver"];

        // Act
        await Subject(Alex).TickTransferAsync(saver, new TickPaydayLine { IsDone = true }, CancellationToken);
        YourPaydayAllocation allocation = await Subject(Alex).GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Transfer(allocation.Payday!, "saver").Progress)
                .IsEqualTo(AllocationLineProgress.ByHand);

            await Assert.That(allocation.Payday!.Lines[1].Progress).IsEqualTo(AllocationLineProgress.ByHand);

            await Assert.That(() => Subject(Alex).TickTransferAsync(Guid.NewGuid(),
                new TickPaydayLine { IsDone = true }, CancellationToken)).Throws<NotFoundException>();

            await Assert.That(() => Subject(Alex).TickLineAsync(allocation.Lines[1].Id,
                new TickPaydayLine { IsDone = true }, CancellationToken)).Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task SaveAllocationAsync_SomeoneNotInTheHousehold_IsNotFound()
    {
        // Arrange
        SavePaydayAllocation allocation = Household();
        allocation.Payers.Add(new PaydayPayer { MemberId = Guid.NewGuid() });

        // Act & Assert
        await Assert.That(() => Subject(Alex).SaveAllocationAsync(allocation, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task GetSharedWithYouAsync_LetSeeIt_ShowsItAsTheyLastSawIt()
    {
        // Arrange
        await LinkAsync();
        await SaveAsync(shown: true);

        // Act
        List<SharedPaydayAllocation> shared = await Subject(Sam).GetSharedWithYouAsync(CancellationToken);

        // Assert
        AllocatedPayday payday = shared.Single().Payday;

        using (Assert.Multiple())
        {
            await Assert.That(shared[0].AccountName).IsNotEmpty();
            await Assert.That(payday.Amount).IsEqualTo(4_450m);
            await Assert.That(payday.People.Single(static x => x.IsYou).Name).IsEqualTo("Sam Example");
            await Assert.That(payday.Transfers.Count).IsEqualTo(4);
            await Assert.That(payday.Left).IsEqualTo(2_850m);
            await Assert.That(await Subject(Alex).GetSharedWithYouAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    [Arguments(false, true, true)]
    [Arguments(true, false, true)]
    [Arguments(true, true, false)]
    public async Task GetSharedWithYouAsync_NotShownOrNotLinkedOrNotPayingIn_IsEmpty(bool shown, bool linked,
        bool samPaysIn)
    {
        // Arrange
        if (linked)
        {
            await LinkAsync();
        }

        await SaveAsync(shown, samPaysIn);

        // Act
        List<SharedPaydayAllocation> shared = await Subject(Sam).GetSharedWithYouAsync(CancellationToken);

        // Assert
        await Assert.That(shared).IsEmpty();
    }

    [Test]
    public async Task GetSharedWithYouAsync_LinkEnded_IsEmpty()
    {
        // Arrange
        await LinkAsync();
        await SaveAsync(shown: true);

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            UserLink link = await context.UserLinks.SingleAsync(CancellationToken);
            link.End(Scenario.UserMappings[Sam], Now);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act & Assert
        await Assert.That(await Subject(Sam).GetSharedWithYouAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task GetChoicesAsync_OffersTheHousehold()
    {
        // Act
        PaydayAllocationChoices choices = await Subject(Alex).GetChoicesAsync(CancellationToken);

        // Assert
        await Assert.That(choices.People.Select(static x => (x.Name, x.IsYou, x.Monthly)))
            .IsEquivalentTo([("Alex Example", true, 3_000m), ("Sam Example", false, 2_000m)]);
    }

    private PaydayTransfer Transfer(AllocatedPayday payday, string account) =>
        payday.Transfers.Single(x => x.ToAccountId == Scenario.AccountMappings[account] &&
                                     x.Kind == PaydayTransferKind.ToAccount);

    private Task<YourPaydayAllocation> SaveAsync(bool shown = false, bool samPaysIn = true,
        string? restAccount = null, DateTime? now = null)
    {
        SavePaydayAllocation allocation = Household();

        if (restAccount is not null)
        {
            allocation.RestAccountId = Scenario.AccountMappings[restAccount];
        }

        allocation.IsShownToPayers = shown;

        if (!samPaysIn)
        {
            allocation.Payers.RemoveAt(1);
        }

        return Subject(Alex, now).SaveAllocationAsync(allocation, CancellationToken);
    }

    private SavePaydayAllocation Household() => new()
    {
        AccountId = Scenario.AccountMappings["shared"],
        Basis = AllocationBasis.HouseholdPay,
        Sharing = PotSharing.KeepSome,
        Payers =
        [
            new PaydayPayer
            {
                MemberId = Scenario.HouseholdMemberMappings["alex"], AccountId = Scenario.AccountMappings["main"],
                Kept = 550m
            },
            new PaydayPayer { MemberId = Scenario.HouseholdMemberMappings["sam"] }
        ],
        Lines =
        [
            new PaydayAllocationLine { Kind = AllocationLineKind.Bills },
            new PaydayAllocationLine
            {
                Kind = AllocationLineKind.Elsewhere, Name = "Rainy day", Amount = AllocationAmount.Fixed, Value = 400m,
                Destination = AllocationDestination.Account,
                DestinationAccountId = Scenario.AccountMappings["saver"]
            }
        ]
    };

    private BillStatus Due(string account, decimal expected) => new()
    {
        Bill = new Bill
        {
            Name = account, Payee = "PAYEE", AccountId = Scenario.AccountMappings[account], AccountName = account
        },
        Periods = [new BillPeriod { Due = new DateOnly(2026, 11, 20), Expected = expected }]
    };

    private async Task LinkAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        UserLink link = new(Scenario.UserMappings[Alex], Scenario.UserMappings[Sam], Now);
        link.Accept(Scenario.UserMappings[Sam], Now);
        context.UserLinks.Add(link);
        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Alex's pay, due on the last working day, with December's in on the 10th.
    /// </summary>
    private async Task PaidEarlyAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        context.PaySchedules.Add(new PaySchedule(Scenario.UserMappings[Alex], new DetectedPay(
            Scenario.AccountMappings["main"], "ACMELTD", "ACME LTD", 3_000m, PayPattern.LastWorkingDay,
            [new DateOnly(2026, 10, 30), new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 10)])));

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// <paramref name="amount"/> moved out of an account, matched as a transfer to the saver.
    /// </summary>
    private async Task MovedToSaverAsync(decimal amount, string from = "shared", DateOnly? on = null,
        string name = "moved")
    {
        DateTime at = (on ?? new DateOnly(2026, 11, 2)).ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);

        await Scenario.Do(s => s.TransactionScenario.WithTransaction(name, from,
            new TransactionDetails($"tx-{name}", "TO SAVER", TransactionType.Debit, "DEBIT", -amount, "GBP", at, false,
                [], TransactionMetadata.None, false)));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid movedId = Scenario.TransactionMappings[name];

        BankTransaction moved = await context.BankTransactions.SingleAsync(x => x.Id == movedId, CancellationToken);

        moved.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, partnerTransactionId: null,
            Scenario.AccountMappings["saver"], Now));

        await context.SaveChangesAsync(CancellationToken);
    }

    private PaydayAllocationService Subject(string username, DateTime? now = null) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<PaydayAllocationService>.Instance,
            new FixedTimeProvider(now ?? Now), new AccountScope(CurrentUserFor(username)),
            Substitute.For<IBudgetsService>(), Substitute.For<ISavingsGoalsService>(),
            Substitute.For<IDebtsService>(), _billsService, Substitute.For<IYearlyCostsService>());
}
