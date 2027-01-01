using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

/// <summary>
/// Each payday's record of the allocation. Lines tick off from money seen moving or by hand, and an amount can be set
/// for one payday. 1,000 is shared out each payday, 200 to the saver, 650 to rent off FinTrack, the rest stays.
/// </summary>
public class PaydayAllocationRecordTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid SaverLineId = Guid.NewGuid();
    private static readonly Guid RentLineId = Guid.NewGuid();
    private static readonly Guid RestLineId = Guid.NewGuid();

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly IBillsService _billsService = Substitute.For<IBillsService>();
    private readonly IYearlyCostsService _yearlyCostsService = Substitute.For<IYearlyCostsService>();

    public PaydayAllocationRecordTests()
    {
        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Budget>());
        _budgetsService.GetOneOffStatusesAsync(true, Arg.Any<CancellationToken>()).Returns([]);

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());

        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), true, Arg.Any<CancellationToken>())
            .Returns(new DebtPayoffPlan
            {
                Settings = new DebtPayoffSettings(),
                Avalanche = new DebtPayoffOutcome(),
                Snowball = new DebtPayoffOutcome(),
                AsTheyAre = new DebtPayoffOutcome()
            });

        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());
    }

    [Test]
    public async Task RefreshAsync_TransferToTheSaver_TicksItsLineAndStoresTheRecord()
    {
        // Arrange, set up before the sync brings the transfers in. The rent's amount moved to the saver doesn't
        // tick the rent
        await SeedAsync();
        await SaveAsync();

        await Scenario
            .Do(s => s.TransactionScenario.WithTransaction("to-saver", "main", Spent("TO SAVER", 200m, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("odd", "main", Spent("TO SAVER", 650m, 3)));

        await MovedToSaverAsync("to-saver");
        await MovedToSaverAsync("odd");

        // Act
        bool changed = await BuildSync().RefreshAsync(CancellationToken);
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        AllocatedPayday payday = allocation.Payday!;

        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(await context.PaydayAllocationMonths.CountAsync(CancellationToken)).IsEqualTo(1);
            await Assert.That(Line(payday, SaverLineId).Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(Line(payday, SaverLineId).DoneOn).IsEqualTo(new DateOnly(2026, 11, 2));
            await Assert.That(Line(payday, RentLineId).Progress).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(Line(payday, RestLineId).Progress).IsEqualTo(AllocationLineProgress.NothingToMove);
            await Assert.That(payday.IsDone).IsFalse();
        }
    }

    [Test]
    public async Task GetAllocationAsync_PaymentOfTheRentBeforeAnySync_ShowsItTicked()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.TransactionScenario.WithTransaction("rent", "main", Spent("LANDLORD", 650m, 1)));

        await SaveAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        await Assert.That(Line(allocation.Payday!, RentLineId).Progress).IsEqualTo(AllocationLineProgress.Seen);
    }

    [Test]
    public async Task RefreshAsync_NothingSetUp_ChangesNothing()
    {
        // Arrange
        await SeedAsync();

        // Act
        bool changed = await BuildSync().RefreshAsync(CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(await context.PaydayAllocationMonths.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task TickLineAsync_EveryLineTicked_IsDone()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync();
        PaydayAllocationService subject = BuildSubject();

        // Act
        await subject.TickLineAsync(SaverLineId, new TickPaydayLine { IsDone = true }, CancellationToken);

        YourPaydayAllocation allocation =
            await subject.TickLineAsync(RentLineId, new TickPaydayLine { IsDone = true }, CancellationToken);

        // Assert
        AllocatedPayday payday = allocation.Payday!;

        using (Assert.Multiple())
        {
            await Assert.That(Line(payday, RentLineId).Progress).IsEqualTo(AllocationLineProgress.ByHand);
            await Assert.That(Line(payday, RentLineId).DoneOn).IsEqualTo(new DateOnly(2026, 11, 4));
            await Assert.That(payday.IsDone).IsTrue();
        }
    }

    [Test]
    public async Task TickLineAsync_Unticked_StaysWaitingThoughItsTransferIsSeen()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.TransactionScenario.WithTransaction("to-saver", "main", Spent("TO SAVER", 200m, 2)));

        await MovedToSaverAsync("to-saver");
        await SaveAsync();
        PaydayAllocationService subject = BuildSubject();

        // Act
        await subject.TickLineAsync(SaverLineId, new TickPaydayLine { IsDone = false }, CancellationToken);
        await BuildSync().RefreshAsync(CancellationToken);
        YourPaydayAllocation allocation = await subject.GetAllocationAsync(CancellationToken);

        // Assert
        await Assert.That(Line(allocation.Payday!, SaverLineId).Progress).IsEqualTo(AllocationLineProgress.Waiting);
    }

    [Test]
    public async Task TickLineAsync_LineStayingPut_IsRefused()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync();

        // Act, Assert
        await Assert.That(() => BuildSubject().TickLineAsync(RestLineId, new TickPaydayLine { IsDone = true },
            CancellationToken)).Throws<Domain.Common.DomainRuleException>();
    }

    [Test]
    public async Task TickLineAsync_NoSuchLineOrNothingSetUp_IsNotFound()
    {
        // Arrange
        await SeedAsync();
        PaydayAllocationService subject = BuildSubject();

        // Act, Assert
        await Assert.That(() => subject.TickLineAsync(SaverLineId, new TickPaydayLine { IsDone = true },
            CancellationToken)).Throws<NotFoundException>();

        await SaveAsync();

        await Assert.That(() => subject.TickLineAsync(Guid.NewGuid(), new TickPaydayLine { IsDone = true },
            CancellationToken)).Throws<NotFoundException>();
    }

    [Test]
    public async Task ChangeLineAmountAsync_ForThisPayday_GivesThatAndKeepsIt()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync();
        PaydayAllocationService subject = BuildSubject();

        // Act
        await subject.ChangeLineAmountAsync(RentLineId, new ChangePaydayLineAmount { Amount = 500m },
            CancellationToken);

        YourPaydayAllocation allocation = await subject.GetAllocationAsync(CancellationToken);

        // Assert, the 150 saved from the rent stays with the rest
        AllocatedPayday payday = allocation.Payday!;

        using (Assert.Multiple())
        {
            await Assert.That(Line(payday, RentLineId).AmountThisMonth).IsEqualTo(500m);
            await Assert.That(Line(payday, RentLineId).Given).IsEqualTo(500m);
            await Assert.That(Line(payday, RestLineId).Given).IsEqualTo(300m);
            await Assert.That(allocation.Lines.Single(x => x.Id == RentLineId).Value).IsEqualTo(650m);
        }
    }

    [Test]
    public async Task ChangeLineAmountAsync_Cleared_UsesTheLinesOwnAgain()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync();
        PaydayAllocationService subject = BuildSubject();

        await subject.ChangeLineAmountAsync(RentLineId, new ChangePaydayLineAmount { Amount = 500m },
            CancellationToken);

        // Act
        YourPaydayAllocation allocation = await subject.ChangeLineAmountAsync(RentLineId,
            new ChangePaydayLineAmount { Amount = null }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Line(allocation.Payday!, RentLineId).AmountThisMonth).IsNull();
            await Assert.That(Line(allocation.Payday!, RentLineId).Given).IsEqualTo(650m);
        }
    }

    [Test]
    public async Task DeleteAllocationAsync_RemovesItsRecordsToo()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync();
        await BuildSync().RefreshAsync(CancellationToken);

        // Act
        await BuildSubject().DeleteAllocationAsync(CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.PaydayAllocationMonths.AnyAsync(CancellationToken)).IsFalse();
    }

    private static AllocatedPaydayLine Line(AllocatedPayday payday, Guid lineId) =>
        payday.Lines.Single(x => x.LineId == lineId);

    private Task<YourPaydayAllocation> SaveAsync() =>
        BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1_000m,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Id = SaverLineId, Kind = AllocationLineKind.Elsewhere, Name = "Saver",
                    Destination = AllocationDestination.Account,
                    DestinationAccountId = Scenario.AccountMappings["saver"], Amount = AllocationAmount.Fixed,
                    Value = 200m
                },
                new PaydayAllocationLine
                {
                    Id = RentLineId, Kind = AllocationLineKind.Elsewhere, Name = "Rent",
                    Destination = AllocationDestination.OffFinTrack, Amount = AllocationAmount.Fixed, Value = 650m
                },
                new PaydayAllocationLine { Id = RestLineId, Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

    /// <summary>
    /// Marks a transaction out of the main account as matched to one into the saver.
    /// </summary>
    private async Task MovedToSaverAsync(string transaction)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings[transaction];

        BankTransaction movedOut = await context.BankTransactions.SingleAsync(x => x.Id == transactionId,
            CancellationToken);

        movedOut.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, partnerTransactionId: null,
            Scenario.AccountMappings["saver"], Now));

        await context.SaveChangesAsync(CancellationToken);
    }

    private static TransactionDetails Spent(string description, decimal amount, int day) =>
        new(Guid.NewGuid().ToString(), description, TransactionType.Debit, "DEBIT", -amount, "GBP",
            new DateTime(2026, 11, day, 9, 0, 0, DateTimeKind.Utc), false, [], TransactionMetadata.None, false);

    private Task<TestingScenario> SeedAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("saver", "bank"));

    private PaydayAllocationService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), _budgetsService,
            _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);

    private PaydayAllocationSyncService BuildSync() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationSyncService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), _budgetsService,
            _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);
}
