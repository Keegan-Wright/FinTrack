using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

/// <summary>
/// Setting an allocation up for the household's pay.
/// </summary>
[Category("Domain")]
public class PaydayAllocationHouseholdTests
{
    private static readonly Guid Shared = Guid.NewGuid();
    private static readonly AllocationPayer Alex = new(Guid.NewGuid(), Guid.NewGuid(), 550m);
    private static readonly AllocationPayer Sam = new(Guid.NewGuid(), null, 0m);

    [Test]
    public async Task ShareHouseholdPay_NobodyOrSomeoneTwiceOrKeepingLessThanNothing_IsRefused()
    {
        // Arrange
        AllocationPayer[][] refused = [[], [Alex, Alex], [Alex with { Kept = -1m }]];

        // Act & Assert
        foreach (AllocationPayer[] payers in refused)
        {
            await Assert.That(() => new PaydayAllocation(Guid.NewGuid(), Shared, PotSharing.KeepSome, payers))
                .Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task ChangeSource_BackToYourOwnPay_ForgetsTheHouseholdAndStopsShowingIt()
    {
        // Arrange
        PaydayAllocation allocation = Household();
        allocation.ShowToPayers(true);

        // Act
        allocation.ChangeSource(Shared, AllocationBasis.Pay, fixedAmount: null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Payers).IsEmpty();
            await Assert.That(allocation.Sharing).IsNull();
            await Assert.That(allocation.IsShownToPayers).IsFalse();
            await Assert.That(() => allocation.ShowToPayers(true)).Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task ChangeSource_ToTheHouseholdsPayWithoutWhoPaysIn_IsRefused() =>
        await Assert.That(() => Household().ChangeSource(Shared, AllocationBasis.HouseholdPay, fixedAmount: null))
            .Throws<DomainRuleException>();

    [Test]
    public async Task ForgetPayAccounts_TheirsGone_StillPaysInFromOneNotSeen()
    {
        // Arrange
        PaydayAllocation allocation = Household();

        // Act
        bool forgot = allocation.ForgetPayAccounts([Alex.AccountId!.Value]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forgot).IsTrue();
            await Assert.That(allocation.Payers[0]).IsEqualTo(Alex with { AccountId = null });
        }
    }

    [Test]
    public async Task MoveAccount_WhereSomeonesPaid_FollowsTheMerge()
    {
        // Arrange
        PaydayAllocation allocation = Household();
        Guid merged = Guid.NewGuid();

        // Act
        allocation.MoveAccount(Alex.AccountId!.Value, merged);

        // Assert
        await Assert.That(allocation.Payers[0].AccountId).IsEqualTo(merged);
    }

    [Test]
    public async Task RemovePayer_TakesOnlyThemOut()
    {
        // Arrange
        PaydayAllocation allocation = Household();

        // Act
        bool removed = allocation.RemovePayer(Sam.MemberId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(allocation.Payers).IsEquivalentTo([Alex]);
        }
    }

    private static PaydayAllocation Household() => new(Guid.NewGuid(), Shared, PotSharing.KeepSome, [Alex, Sam]);
}
