using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

/// <summary>
/// A household payday's transfers ticking off. Alex pays in 1,000, 300 goes on to the saver for two lines and 200 rent
/// goes off FinTrack.
/// </summary>
[Category("Domain")]
public class PaydayAllocationMonthHouseholdTests
{
    private static readonly DateOnly PayDay = new(2026, 11, 1);
    private static readonly Guid Shared = Guid.NewGuid();
    private static readonly Guid AlexsAccount = Guid.NewGuid();
    private static readonly Guid Saver = Guid.NewGuid();
    private static readonly Guid Alex = Guid.NewGuid();

    private static readonly AllocationLine Food = Line(100m, AllocationDestination.Account);
    private static readonly AllocationLine Holiday = Line(200m, AllocationDestination.Account);
    private static readonly AllocationLine Rent = Line(200m, AllocationDestination.OffFinTrack);
    private static readonly AllocationLine Stays = Line(50m, AllocationDestination.StaysInAccount);

    private readonly PaydayAllocationMonth _month = new(Guid.NewGuid(), PayDay, PayDay.AddMonths(1));

    [Test]
    public async Task Refresh_SeveralTransfersAddingUp_TicksItAndEveryLineItsFor()
    {
        // Act
        _month.Refresh(Pot(), [], [Out(120m, 2, Saver), Out(180m, 4, Saver)]);

        // Assert
        AllocationMonthTransfer toSaver = Transfer(Saver);

        using (Assert.Multiple())
        {
            await Assert.That(toSaver.Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(toSaver.DoneOn).IsEqualTo(new DateOnly(2026, 11, 4));
            await Assert.That(LineOf(Food).Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(LineOf(Holiday).Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(LineOf(Rent).Progress).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(LineOf(Stays).Progress).IsEqualTo(AllocationLineProgress.NothingToMove);
            await Assert.That(_month.IsDone).IsFalse();
        }
    }

    [Test]
    public async Task Refresh_RestMovedOn_OnlyCountsMoneyLeavingTheRightAccount()
    {
        // Arrange, everything moves on as there are no bills, and the rent is paid from the second account
        Guid spending = Guid.NewGuid();

        HouseholdPot pot = HouseholdPotCalculator.Share(Shared, PotSharing.KeepSome,
            [new PotEarner(new AllocationPayer(Alex, AlexsAccount, 0m), "Alex", 1_000m, IsExpected: false)],
            [Rent], AllocationTargets.None, restAccountId: spending);

        AllocationMoneyOut wrongAccount = Out(200m, 3, null) with { FromAccountId = Shared };

        // Act
        _month.Refresh(pot, [], [Out(1_000m, 2, spending) with { FromAccountId = Shared }, wrongAccount]);
        AllocationLineProgress paidFromTheWrongOne = Transfer(Rent.Id).Progress;
        _month.Refresh(pot, [], [wrongAccount, Out(200m, 4, null) with { FromAccountId = spending }]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(paidFromTheWrongOne).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(Transfer(Rent.Id).Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(Transfer(Rent.Id).DoneOn).IsEqualTo(new DateOnly(2026, 11, 4));
            await Assert.That(Transfer(spending).Progress).IsEqualTo(AllocationLineProgress.Waiting);
        }
    }

    [Test]
    public async Task Refresh_OnlySomeMoved_WaitsAndSaysHowMuch()
    {
        // Act
        _month.Refresh(Pot(), [In(400m, 1, AlexsAccount)], [Out(120m, 2, Saver)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Transfer(Alex).Moved).IsEqualTo(400m);
            await Assert.That(Transfer(Alex).IsDone).IsFalse();
            await Assert.That(Transfer(Saver).Moved).IsEqualTo(120m);
            await Assert.That(LineOf(Food).Progress).IsEqualTo(AllocationLineProgress.Waiting);
        }
    }

    [Test]
    public async Task Refresh_MatchedToThePersonByName_CountsAsThemPayingIn()
    {
        // Act
        _month.Refresh(Pot(), [In(1_000m, 1, fromAccount: null, fromMember: Alex)], []);

        // Assert
        await Assert.That(Transfer(Alex).Progress).IsEqualTo(AllocationLineProgress.Seen);
    }

    [Test]
    public async Task Refresh_RentOfAnotherAmountOrToTheSaver_DoesNotTickTheRent()
    {
        // Act
        _month.Refresh(Pot(), [], [Out(150m, 2, to: null), Out(200m, 2, Saver)]);

        // Assert
        await Assert.That(Transfer(Rent.Id).IsDone).IsFalse();
    }

    [Test]
    public async Task Refresh_EverythingMoved_IsDoneAndRefreshingAgainChangesNothing()
    {
        // Arrange
        AllocationMoneyIn[] moneyIn = [In(1_000m, 1, AlexsAccount)];
        AllocationMoneyOut[] moneyOut = [Out(300m, 2, Saver), Out(200m, 2, to: null)];

        // Act
        bool changed = _month.Refresh(Pot(), moneyIn, moneyOut);
        bool changedAgain = _month.Refresh(Pot(), moneyIn, moneyOut);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_month.IsDone).IsTrue();
            await Assert.That(changed).IsTrue();
            await Assert.That(changedAgain).IsFalse();
        }
    }

    [Test]
    public async Task TickTransfer_ByHandThenUnticked_StaysOpenWhateverIsSeen()
    {
        // Arrange
        _month.Refresh(Pot(), [], []);

        // Act
        _month.TickTransfer(Saver, isDone: true, PayDay);
        _month.Refresh(Pot(), [], []);
        AllocationLineProgress ticked = LineOf(Food).Progress;
        _month.TickTransfer(Saver, isDone: false, PayDay);
        _month.Refresh(Pot(), [], [Out(300m, 2, Saver)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ticked).IsEqualTo(AllocationLineProgress.ByHand);
            await Assert.That(Transfer(Saver).IsDone).IsFalse();
            await Assert.That(LineOf(Food).Progress).IsEqualTo(AllocationLineProgress.Waiting);
        }
    }

    [Test]
    public async Task TickTransfer_NoSuchTransfer_IsRefused() =>
        await Assert.That(() => _month.TickTransfer(Guid.NewGuid(), isDone: true, PayDay))
            .Throws<DomainRuleException>();

    [Test]
    public async Task MoveAccount_ATransferToTheMergedAccount_FollowsIt()
    {
        // Arrange
        Guid merged = Guid.NewGuid();
        _month.Refresh(Pot(), [], []);

        // Act
        bool moved = _month.MoveAccount(Saver, merged);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(Transfer(merged).ToAccountId).IsEqualTo(merged);
        }
    }

    [Test]
    public async Task Refresh_NoLongerTheHouseholds_ClearsWhoPaysInAndTheTransfers()
    {
        // Arrange
        _month.Refresh(Pot(), [], []);

        // Act
        _month.Refresh(new AllocationResult(100m, []), isExpected: false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_month.People).IsEmpty();
            await Assert.That(_month.Transfers).IsEmpty();
        }
    }

    private AllocationMonthTransfer Transfer(Guid id) => _month.Transfers.Single(x => x.Id == id);

    private AllocationMonthLine LineOf(AllocationLine line) => _month.Lines.Single(x => x.LineId == line.Id);

    private static HouseholdPot Pot() => HouseholdPotCalculator.Share(Shared, PotSharing.KeepSome,
        [new PotEarner(new AllocationPayer(Alex, AlexsAccount, 0m), "Alex", 1_000m, IsExpected: false)],
        [Food, Holiday, Rent, Stays], AllocationTargets.None);

    private static AllocationMoneyIn In(decimal amount, int day, Guid? fromAccount, Guid? fromMember = null) =>
        new(Guid.NewGuid(), amount, new DateOnly(2026, 11, day), fromAccount, fromMember);

    private static AllocationMoneyOut Out(decimal amount, int day, Guid? to) =>
        new(Guid.NewGuid(), amount, new DateOnly(2026, 11, day), to);

    private static AllocationLine Line(decimal amount, AllocationDestination destination) => new(Guid.NewGuid(),
        AllocationLineKind.Elsewhere, TargetId: null, "Line", destination,
        destination == AllocationDestination.Account ? Saver : null, AllocationAmount.Fixed, amount,
        FullLimit: false);
}
