using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

[Category("Domain")]
public class PaydayAllocationTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid Current = Guid.NewGuid();
    private static readonly Guid Saver = Guid.NewGuid();

    [Test]
    public async Task New_FixedAmount_KeepsIt()
    {
        // Act
        PaydayAllocation allocation = new(UserId, Current, AllocationBasis.FixedAmount, 2_400m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.AccountId).IsEqualTo(Current);
            await Assert.That(allocation.Basis).IsEqualTo(AllocationBasis.FixedAmount);
            await Assert.That(allocation.FixedAmount).IsEqualTo(2_400m);
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task New_FixedAmountNotMoreThanNothing_Throws(int? amount)
    {
        // Act, Assert
        await Assert.That(() => new PaydayAllocation(UserId, Current, AllocationBasis.FixedAmount, amount))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangeSource_ToPay_DropsTheFixedAmount()
    {
        // Arrange
        PaydayAllocation allocation = new(UserId, Current, AllocationBasis.FixedAmount, 2_400m);

        // Act
        allocation.ChangeSource(Current, AllocationBasis.Pay, 2_400m);

        // Assert
        await Assert.That(allocation.FixedAmount).IsNull();
    }

    [Test]
    public async Task New_MovedInFromAnotherAccount_KeepsThatAccount()
    {
        // Act
        PaydayAllocation allocation = new(UserId, Current, AllocationBasis.MovedIn, fixedAmount: null, Saver);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Basis).IsEqualTo(AllocationBasis.MovedIn);
            await Assert.That(allocation.FromAccountId).IsEqualTo(Saver);
        }
    }

    [Test]
    public async Task New_MovedInWithoutAnotherAccount_Throws()
    {
        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(() => new PaydayAllocation(UserId, Current, AllocationBasis.MovedIn, null))
                .Throws<DomainRuleException>();

            await Assert.That(() => new PaydayAllocation(UserId, Current, AllocationBasis.MovedIn, null, Current))
                .Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task ChangeSource_FromMovedIn_DropsTheAccountItCameFrom()
    {
        // Arrange
        PaydayAllocation allocation = new(UserId, Current, AllocationBasis.MovedIn, fixedAmount: null, Saver);

        // Act
        allocation.ChangeSource(Current, AllocationBasis.AllMoneyIn, null, Saver);

        // Assert
        await Assert.That(allocation.FromAccountId).IsNull();
    }

    [Test]
    public async Task MoveAccount_TheAccountMovedInFrom_MovesIt()
    {
        // Arrange
        Guid hidden = Guid.NewGuid();
        Guid shown = Guid.NewGuid();
        PaydayAllocation allocation = new(UserId, Current, AllocationBasis.MovedIn, fixedAmount: null, hidden);

        // Act
        bool moved = allocation.MoveAccount(hidden, shown);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(allocation.FromAccountId).IsEqualTo(shown);
        }
    }

    [Test]
    public async Task ReplaceLines_KeepsThemInOrder()
    {
        // Arrange
        PaydayAllocation allocation = Allocation();
        AllocationLine bills = Line(AllocationLineKind.Bills);
        AllocationLine remainder = Line(AllocationLineKind.Remainder);

        // Act
        allocation.ReplaceLines([bills, remainder]);

        // Assert
        await Assert.That(allocation.Lines).IsEquivalentTo([bills, remainder],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task ReplaceLines_NewLines_AreGivenTheirOwnIds()
    {
        // Arrange
        PaydayAllocation allocation = Allocation();
        AllocationLine kept = Line(AllocationLineKind.Bills);

        // Act
        allocation.ReplaceLines([
            kept, Line(AllocationLineKind.Remainder) with { Id = Guid.Empty },
            Line(AllocationLineKind.Bills) with { Id = Guid.Empty }
        ]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Lines[0].Id).IsEqualTo(kept.Id);
            await Assert.That(allocation.Lines.All(static x => x.Id != Guid.Empty)).IsTrue();
            await Assert.That(allocation.Lines.Select(static x => x.Id).Distinct().Count()).IsEqualTo(3);
        }
    }

    [Test]
    public async Task ReplaceLines_TwoRemainders_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Remainder), Line(AllocationLineKind.Remainder)]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_TooMany_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                Enumerable.Range(0, PaydayAllocation.MaximumLines + 1).Select(_ => Line(AllocationLineKind.Bills))))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_SameIdTwice_Throws()
    {
        // Arrange
        AllocationLine bills = Line(AllocationLineKind.Bills);

        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines([bills, bills])).Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_BudgetLineWithoutABudget_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines([Line(AllocationLineKind.Budget)]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_BillsPointingAtSomething_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Bills) with { TargetId = Guid.NewGuid() }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_ElsewhereIntoAnAsset_IsKept()
    {
        // Arrange
        PaydayAllocation allocation = Allocation();
        Guid pension = Guid.NewGuid();

        // Act
        allocation.ReplaceLines([Pension(pension)]);

        // Assert
        await Assert.That(allocation.Lines[0].TargetId).IsEqualTo(pension);
    }

    [Test]
    public async Task RemoveDeletedAsset_TakesItOffItsLines_LeavingThemGoingElsewhere()
    {
        // Arrange
        PaydayAllocation allocation = Allocation();
        Guid pension = Guid.NewGuid();
        Guid isa = Guid.NewGuid();
        allocation.ReplaceLines([Pension(pension), Pension(isa)]);

        // Act
        bool removed = allocation.RemoveDeletedAsset(pension);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(allocation.Lines[0].TargetId).IsNull();
            await Assert.That(allocation.Lines[0].Name).IsEqualTo("Pension top-up");
            await Assert.That(allocation.Lines[1].TargetId).IsEqualTo(isa);
        }
    }

    [Test]
    public async Task RemoveDeletedAsset_NoLineForIt_ChangesNothing()
    {
        // Arrange
        PaydayAllocation allocation = Allocation();
        allocation.ReplaceLines([Pension(Guid.NewGuid())]);

        // Act, Assert
        await Assert.That(allocation.RemoveDeletedAsset(Guid.NewGuid())).IsFalse();
    }

    [Test]
    public async Task ReplaceLines_ElsewhereWithoutAName_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Elsewhere) with { Amount = AllocationAmount.Fixed, Value = 10m }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_ElsewhereWithoutAnAmount_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Elsewhere) with { Name = "Pension" }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_ToAnAccountWithoutOne_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Bills) with { Destination = AllocationDestination.Account }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    [Arguments(0)]
    [Arguments(101)]
    public async Task ReplaceLines_PercentOutOfRange_Throws(int percent)
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Bills) with { Amount = AllocationAmount.Percent, Value = percent }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ReplaceLines_RemainderWithAnAmount_Throws()
    {
        // Act, Assert
        await Assert.That(() => Allocation().ReplaceLines(
                [Line(AllocationLineKind.Remainder) with { Amount = AllocationAmount.Fixed, Value = 10m }]))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task MoveAccount_MovesTheSourceAndEveryLineGoingToIt()
    {
        // Arrange
        Guid shown = Guid.NewGuid();
        PaydayAllocation allocation = Allocation();

        allocation.ReplaceLines([
            Line(AllocationLineKind.Bills) with
            {
                Destination = AllocationDestination.Account, DestinationAccountId = Current
            },
            Line(AllocationLineKind.Remainder) with
            {
                Destination = AllocationDestination.Account, DestinationAccountId = Saver
            }
        ]);

        // Act
        bool moved = allocation.MoveAccount(Current, shown);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(allocation.AccountId).IsEqualTo(shown);
            await Assert.That(allocation.Lines[0].DestinationAccountId).IsEqualTo(shown);
            await Assert.That(allocation.Lines[1].DestinationAccountId).IsEqualTo(Saver);
        }
    }

    [Test]
    public async Task MoveAccount_NotUsed_ChangesNothing()
    {
        // Act
        bool moved = Allocation().MoveAccount(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        await Assert.That(moved).IsFalse();
    }

    private static PaydayAllocation Allocation() => new(UserId, Current, AllocationBasis.Pay, fixedAmount: null);

    private static AllocationLine Pension(Guid assetId) => Line(AllocationLineKind.Elsewhere) with
    {
        TargetId = assetId, Name = "Pension top-up", Destination = AllocationDestination.OffFinTrack,
        Amount = AllocationAmount.Fixed, Value = 200m
    };

    private static AllocationLine Line(AllocationLineKind kind) => new(Guid.NewGuid(), kind, TargetId: null,
        Name: null, AllocationDestination.StaysInAccount, DestinationAccountId: null, AllocationAmount.Suggested,
        Value: null, FullLimit: false);
}
