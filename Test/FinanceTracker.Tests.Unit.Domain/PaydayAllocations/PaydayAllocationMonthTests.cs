using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

public class PaydayAllocationMonthTests
{
    private static readonly DateOnly PayDay = new(2026, 3, 25);
    private static readonly Guid Saver = Guid.NewGuid();
    private static readonly AllocationLine Bills = Line(AllocationLineKind.Bills, AllocationDestination.StaysInAccount);
    private static readonly AllocationLine Saving = Line(AllocationLineKind.Elsewhere, AllocationDestination.Account,
        Saver);
    private static readonly AllocationLine Rent = Line(AllocationLineKind.Elsewhere, AllocationDestination.OffFinTrack);

    [Test]
    public async Task Refresh_LineStayingPut_HasNothingToMove()
    {
        // Arrange
        PaydayAllocationMonth month = Month();

        // Act
        bool changed = month.Refresh(Result((Bills, 800m), (Saving, 200m)), isExpected: false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.NothingToMove);
            await Assert.That(month.Lines[1].Progress).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(month.IsDone).IsFalse();
        }
    }

    [Test]
    public async Task Refresh_LineGettingNothing_HasNothingToMove()
    {
        // Arrange
        PaydayAllocationMonth month = Month();

        // Act
        month.Refresh(Result((Saving, 0m)), isExpected: false);

        // Assert
        await Assert.That(month.IsDone).IsTrue();
    }

    [Test]
    public async Task TickOffBy_TransferOfTheAmountToTheAccount_TicksTheLine()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m), (Rent, 650m));
        Guid transferId = Guid.NewGuid();
        Guid paymentId = Guid.NewGuid();

        // Act
        bool ticked = month.TickOffBy([
            new AllocationMoneyOut(transferId, 200m, PayDay.AddDays(1), Saver),
            new AllocationMoneyOut(paymentId, 650m, PayDay.AddDays(2), ToAccountId: null)
        ]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ticked).IsTrue();
            await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.Seen);
            await Assert.That(month.Lines[0].TransactionId).IsEqualTo(transferId);
            await Assert.That(month.Lines[0].DoneOn).IsEqualTo(PayDay.AddDays(1));
            await Assert.That(month.Lines[1].TransactionId).IsEqualTo(paymentId);
            await Assert.That(month.IsDone).IsTrue();
        }
    }

    [Test]
    public async Task TickOffBy_WrongAmountOrAccount_LeavesItWaiting()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m), (Rent, 650m));

        // Act, a transfer for the rent's amount isn't a payment off FinTrack
        bool ticked = month.TickOffBy([
            new AllocationMoneyOut(Guid.NewGuid(), 199.99m, PayDay, Saver),
            new AllocationMoneyOut(Guid.NewGuid(), 200m, PayDay, Guid.NewGuid()),
            new AllocationMoneyOut(Guid.NewGuid(), 650m, PayDay, Saver)
        ]);

        // Assert
        await Assert.That(ticked).IsFalse();
    }

    [Test]
    public async Task TickOffBy_TwoLinesSameAmount_EachTakesItsOwnTransaction()
    {
        // Arrange
        AllocationLine other = Saving with { Id = Guid.NewGuid() };
        PaydayAllocationMonth month = Month((Saving, 200m), (other, 200m));
        Guid first = Guid.NewGuid();

        // Act, one transfer, then the second comes a sync later
        month.TickOffBy([new AllocationMoneyOut(first, 200m, PayDay, Saver)]);

        month.TickOffBy([
            new AllocationMoneyOut(first, 200m, PayDay, Saver),
            new AllocationMoneyOut(Guid.NewGuid(), 200m, PayDay.AddDays(1), Saver)
        ]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(month.Lines[0].TransactionId).IsEqualTo(first);
            await Assert.That(month.Lines[1].TransactionId).IsNotEqualTo(first).And.IsNotNull();
        }
    }

    [Test]
    public async Task Refresh_SameDestination_KeepsTheTick()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));
        month.TickOff(Saving.Id, PayDay);

        // Act
        month.Refresh(Result((Saving, 200m)), isExpected: false);

        // Assert
        await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.ByHand);
    }

    [Test]
    public async Task Refresh_DestinationChanged_StartsItAgain()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));
        month.TickOff(Saving.Id, PayDay);
        AllocationLine moved = Saving with { DestinationAccountId = Guid.NewGuid() };

        // Act
        month.Refresh(Result((moved, 200m)), isExpected: false);

        // Assert
        await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.Waiting);
    }

    [Test]
    public async Task Untick_KeepsItOpenAgainstWhatsSeen()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));
        AllocationMoneyOut transfer = new(Guid.NewGuid(), 200m, PayDay, Saver);
        month.TickOffBy([transfer]);

        // Act
        month.Untick(Saving.Id);
        bool ticked = month.TickOffBy([transfer]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ticked).IsFalse();
            await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.Waiting);
            await Assert.That(month.Lines[0].KeptOpen).IsTrue();
        }
    }

    [Test]
    public async Task TickOff_ByHandAfterUntick_IsDoneAgain()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));
        month.Untick(Saving.Id);

        // Act
        month.TickOff(Saving.Id, PayDay.AddDays(3));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(month.Lines[0].Progress).IsEqualTo(AllocationLineProgress.ByHand);
            await Assert.That(month.Lines[0].DoneOn).IsEqualTo(PayDay.AddDays(3));
            await Assert.That(month.Lines[0].KeptOpen).IsFalse();
        }
    }

    [Test]
    public async Task TickOff_LineWithNothingToMove_Throws()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Bills, 800m));

        // Act
        Action act = () => month.TickOff(Bills.Id, PayDay);

        // Assert
        await Assert.That(act).Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangeAmountThisMonth_KeptThroughRefresh()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));

        // Act
        month.ChangeAmountThisMonth(Saving.Id, 150m);
        month.Refresh(Result((Saving, 150m)), isExpected: false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(month.AmountsThisMonth()[Saving.Id]).IsEqualTo(150m);
            await Assert.That(month.Lines[0].Given).IsEqualTo(150m);
        }
    }

    [Test]
    public async Task ChangeAmountThisMonth_Remainder_Throws()
    {
        // Arrange
        AllocationLine remainder = Line(AllocationLineKind.Remainder, AllocationDestination.OffFinTrack);
        PaydayAllocationMonth month = Month((remainder, 50m));

        // Act
        Action act = () => month.ChangeAmountThisMonth(remainder.Id, 20m);

        // Assert
        await Assert.That(act).Throws<DomainRuleException>();
    }

    [Test]
    public async Task MoveAccount_MovesTheDestination()
    {
        // Arrange
        PaydayAllocationMonth month = Month((Saving, 200m));
        Guid into = Guid.NewGuid();

        // Act
        bool moved = month.MoveAccount(Saver, into);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(month.Lines[0].DestinationAccountId).IsEqualTo(into);
        }
    }

    [Test]
    public async Task Refresh_ElsewhereIntoAnAsset_KeepsTheAsset()
    {
        // Arrange
        Guid pension = Guid.NewGuid();

        // Act
        PaydayAllocationMonth month = Month((Rent with { TargetId = pension }, 200m), (Saving, 100m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(month.Lines[0].AssetId).IsEqualTo(pension);
            await Assert.That(month.Lines[1].AssetId).IsNull();
        }
    }

    [Test]
    public async Task LinesInto_TickedOrSeen_AreTheAssets_ButNotThoseWaiting()
    {
        // Arrange
        Guid pension = Guid.NewGuid();
        AllocationLine byHand = Rent with { TargetId = pension };
        AllocationLine waiting = Rent with { Id = Guid.NewGuid(), TargetId = pension };
        PaydayAllocationMonth month = Month((byHand, 200m), (waiting, 50m));
        month.TickOff(byHand.Id, PayDay.AddDays(1));

        // Act
        List<AllocationMonthLine> lines = [.. month.LinesInto(pension, new HashSet<Guid>())];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(lines.Count).IsEqualTo(1);
            await Assert.That(lines[0].Given).IsEqualTo(200m);
            await Assert.That(lines[0].DoneOn).IsEqualTo(PayDay.AddDays(1));
        }
    }

    [Test]
    public async Task LinesInto_SeenByATransactionLinkedToTheAsset_IsLeftOut()
    {
        // Arrange
        Guid pension = Guid.NewGuid();
        Guid paymentId = Guid.NewGuid();
        PaydayAllocationMonth month = Month((Rent with { TargetId = pension }, 200m));
        month.TickOffBy([new AllocationMoneyOut(paymentId, 200m, PayDay.AddDays(2), ToAccountId: null)]);

        // Act
        List<AllocationMonthLine> counted = [.. month.LinesInto(pension, new HashSet<Guid>())];
        List<AllocationMonthLine> linked = [.. month.LinesInto(pension, new HashSet<Guid> { paymentId })];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(counted.Count).IsEqualTo(1);
            await Assert.That(linked).IsEmpty();
        }
    }

    [Test]
    public async Task LinesInto_AnotherAsset_IsLeftOut()
    {
        // Arrange
        AllocationLine line = Rent with { TargetId = Guid.NewGuid() };
        PaydayAllocationMonth month = Month((line, 200m));
        month.TickOff(line.Id, PayDay);

        // Act, Assert
        await Assert.That(month.LinesInto(Guid.NewGuid(), new HashSet<Guid>())).IsEmpty();
    }

    private static PaydayAllocationMonth Month(params (AllocationLine Line, decimal Given)[] lines)
    {
        PaydayAllocationMonth month = new(Guid.NewGuid(), PayDay, PayDay.AddMonths(1));
        month.Refresh(Result(lines), isExpected: false);

        return month;
    }

    private static AllocationResult Result(params (AllocationLine Line, decimal Given)[] lines) =>
        new(lines.Sum(static x => x.Given),
            [.. lines.Select(static x => new AllocatedLine(x.Line, "Line", x.Given, x.Given, IsMissing: false))]);

    private static AllocationLine Line(AllocationLineKind kind, AllocationDestination destination,
        Guid? accountId = null) => new(Guid.NewGuid(), kind, TargetId: null, Name: null, destination, accountId,
        AllocationAmount.Suggested, Value: null, FullLimit: false);
}
