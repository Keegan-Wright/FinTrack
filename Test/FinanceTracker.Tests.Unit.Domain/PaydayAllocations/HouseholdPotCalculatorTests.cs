using FinanceTracker.Domain.PaydayAllocations;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

/// <summary>
/// Sharing out a household's pay, Alex on 3,000 and Sam on 2,000 unless a test says otherwise.
/// </summary>
[Category("Domain")]
public class HouseholdPotCalculatorTests
{
    private static readonly Guid Shared = Guid.NewGuid();
    private static readonly Guid AlexsAccount = Guid.NewGuid();
    private static readonly Guid Saver = Guid.NewGuid();
    private static readonly Guid Card = Guid.NewGuid();
    private static readonly Guid Spending = Guid.NewGuid();
    private static readonly Guid Alex = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();

    [Test]
    public async Task Share_KeepSome_PaysInTheRestAndLeavesWhatsNotAskedFor()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, Earners(alexKeeps: 550m, samKeeps: 400m), Fixed(3_000m));

        // Assert
        using (Assert.Multiple())
        {
            await AssertPaysInAsync(pot, 2_450m, 1_600m);
            await Assert.That(pot.Result.Amount).IsEqualTo(4_050m);
            await Assert.That(pot.Result.Left).IsEqualTo(1_050m);
        }
    }

    [Test]
    public async Task Share_KeepingMoreThanTheyrePaid_PaysInNothing()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, Earners(alexKeeps: 0m, samKeeps: 2_500m));

        // Assert
        using (Assert.Multiple())
        {
            await AssertPaysInAsync(pot, 3_000m, 0m);
            await Assert.That(pot.Transfers.Any(static x => x.Id == Sam)).IsFalse();
        }
    }

    [Test]
    public async Task Share_ByIncome_SplitsOnlyWhatsAskedForAndGivesTheRemainderNothing()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.ByIncome, Earners(), Fixed(1_000m), Remainder());

        // Assert
        using (Assert.Multiple())
        {
            await AssertPaysInAsync(pot, 600m, 400m);
            await Assert.That(pot.Result.Amount).IsEqualTo(1_000m);
            await Assert.That(pot.Result.Left).IsEqualTo(0m);
            await Assert.That(pot.Result.Lines[1].Given).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Share_Evenly_SomeoneRunningOutIsCoveredByTheOther()
    {
        // Act, 2,250 each is more than Sam has
        HouseholdPot pot = Share(PotSharing.Evenly, Earners(), Fixed(4_500m));

        // Assert
        await AssertPaysInAsync(pot, 2_500m, 2_000m);
    }

    [Test]
    [Arguments(PotSharing.Evenly)]
    [Arguments(PotSharing.ByIncome)]
    public async Task Share_OddPennies_AddUpToExactlyWhatsAskedFor(PotSharing sharing)
    {
        // Act
        HouseholdPot pot = Share(sharing, Earners(alexIncome: 1_000m, samIncome: 2_000m), Fixed(100.01m));

        // Assert
        await Assert.That(pot.Shares.Sum(static x => x.PaysIn)).IsEqualTo(100.01m);
    }

    [Test]
    [Arguments(PotSharing.Evenly)]
    [Arguments(PotSharing.ByIncome)]
    public async Task Share_MoreAskedThanEveryoneHas_PaysInEverythingAndIsShort(PotSharing sharing)
    {
        // Act
        HouseholdPot pot = Share(sharing, Earners(), Fixed(6_000m));

        // Assert
        using (Assert.Multiple())
        {
            await AssertPaysInAsync(pot, 3_000m, 2_000m);
            await Assert.That(pot.Result.ShortBy).IsEqualTo(1_000m);
        }
    }

    [Test]
    public async Task Share_NobodyPaid_IsAllShort()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.Evenly, Earners(alexIncome: 0m, samIncome: 0m), Fixed(100m));

        // Assert
        using (Assert.Multiple())
        {
            await AssertPaysInAsync(pot, 0m, 0m);
            await Assert.That(pot.Transfers).IsEmpty();
            await Assert.That(pot.Result.ShortBy).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task Share_LinesToTheSameAccount_AreOneTransfer()
    {
        // Arrange
        AllocationLine food = Fixed(350m, Saver);
        AllocationLine holiday = Fixed(150m, Saver);
        AllocationLine rent = Fixed(900m) with { Destination = AllocationDestination.OffFinTrack };
        AllocationLine stays = Fixed(200m, Shared);

        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, Earners(), food, holiday, rent, stays);

        // Assert, in the order they're made, and nothing for the line staying in the shared account
        AllocationTransfer toSaver = pot.Transfers.Single(static x => x.Id == Saver);

        using (Assert.Multiple())
        {
            await Assert.That(pot.Transfers.Select(static x => x.Kind)).IsEquivalentTo(
            [
                AllocationTransferKind.PayIn, AllocationTransferKind.PayIn, AllocationTransferKind.ToAccount,
                AllocationTransferKind.OffFinTrack
            ], CollectionOrdering.Matching);

            await Assert.That(toSaver.Amount).IsEqualTo(500m);
            await Assert.That(toSaver.Parts.Select(static x => x.LineId)).IsEquivalentTo([food.Id, holiday.Id]);
            await Assert.That(pot.Transfers[3].Id).IsEqualTo(rent.Id);
        }
    }

    [Test]
    public async Task Share_Bills_GoToTheAccountsTheyrePaidFrom()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, Earners(), Bills());

        // Assert, 800 of the 1,000 are paid from the shared account
        AllocationTransfer toCard = pot.Transfers.Single(static x => x.Kind == AllocationTransferKind.ToAccount);

        using (Assert.Multiple())
        {
            await Assert.That(toCard.Id).IsEqualTo(Card);
            await Assert.That(toCard.Amount).IsEqualTo(200m);
        }
    }

    [Test]
    public async Task Share_NotEnoughForTheBills_CoversThoseFromTheSharedAccountFirst()
    {
        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, Earners(alexIncome: 900m, samIncome: 0m), Bills());

        // Assert
        await Assert.That(pot.Transfers.Single(static x => x.Id == Card).Amount).IsEqualTo(100m);
    }

    [Test]
    public async Task Share_PaidStraightIntoTheSharedAccount_HasNothingToMoveIn()
    {
        // Arrange
        PotEarner paidIn = new(new AllocationPayer(Alex, Shared, 0m), "Alex", 3_000m, IsExpected: false);

        // Act
        HouseholdPot pot = Share(PotSharing.KeepSome, [paidIn]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pot.Result.Amount).IsEqualTo(3_000m);
            await Assert.That(pot.Transfers).IsEmpty();
        }
    }

    [Test]
    public async Task Share_MovingTheRestOn_KeepsItsBillsAndPaysTheLinesFromTheOther()
    {
        // Arrange
        AllocationLine pension = Fixed(600m) with { Destination = AllocationDestination.OffFinTrack };

        // Act, 800 of bills are paid from the shared account and 200 from the card
        HouseholdPot pot = ShareMovingOn(Bills(), Fixed(400m, Saver), pension, Fixed(100m, Spending), Fixed(50m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pot.Transfers.Where(static x => x.Kind != AllocationTransferKind.PayIn)
                .Select(static x => (x.Kind, x.FromAccountId, x.ToAccountId, x.Amount))).IsEquivalentTo(
            [
                (AllocationTransferKind.MoveOn, (Guid?)Shared, (Guid?)Spending, 4_200m),
                (AllocationTransferKind.ToAccount, Spending, Card, 200m),
                (AllocationTransferKind.ToAccount, Spending, Saver, 400m),
                (AllocationTransferKind.OffFinTrack, Spending, null, 600m)
            ], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Share_MovingTheRestOn_ALineSentToTheSharedAccountStaysThere()
    {
        // Act
        HouseholdPot pot = ShareMovingOn(Bills(), Fixed(300m, Shared));

        // Assert
        AllocationTransfer movesOn = pot.Transfers.Single(static x => x.Kind == AllocationTransferKind.MoveOn);
        await Assert.That(movesOn.Amount).IsEqualTo(3_900m);
    }

    [Test]
    public async Task Share_MovingTheRestOn_BillsPaidFromTheOtherStayInIt()
    {
        // Act
        HouseholdPot pot = HouseholdPotCalculator.Share(Shared, PotSharing.KeepSome, Earners(), [Bills()], Targets(),
            restAccountId: Card);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pot.Transfers.Any(static x => x.Kind == AllocationTransferKind.ToAccount)).IsFalse();
            await Assert.That(pot.Transfers.Single(static x => x.Id == Card).Amount).IsEqualTo(4_200m);
        }
    }

    [Test]
    public async Task Share_OnlyEnoughForTheSharedAccountsBills_MovesNothingOn()
    {
        // Act
        HouseholdPot pot = HouseholdPotCalculator.Share(Shared, PotSharing.KeepSome,
            Earners(alexIncome: 700m, samIncome: 0m), [Bills()], Targets(), restAccountId: Spending);

        // Assert
        await Assert.That(pot.Transfers.All(static x => x.Kind == AllocationTransferKind.PayIn)).IsTrue();
    }

    private static HouseholdPot ShareMovingOn(params AllocationLine[] lines) =>
        HouseholdPotCalculator.Share(Shared, PotSharing.KeepSome, Earners(), lines, Targets(),
            restAccountId: Spending);

    private static async Task AssertPaysInAsync(HouseholdPot pot, params decimal[] expected) =>
        await Assert.That(pot.Shares.Select(static x => x.PaysIn))
            .IsEquivalentTo(expected, CollectionOrdering.Matching);

    private static HouseholdPot Share(PotSharing sharing, IReadOnlyList<PotEarner> earners,
        params AllocationLine[] lines) => HouseholdPotCalculator.Share(Shared, sharing, earners, lines, Targets());

    private static PotEarner[] Earners(decimal alexKeeps = 0m, decimal samKeeps = 0m, decimal alexIncome = 3_000m,
        decimal samIncome = 2_000m) =>
    [
        new(new AllocationPayer(Alex, AlexsAccount, alexKeeps), "Alex", alexIncome, IsExpected: false),
        new(new AllocationPayer(Sam, AccountId: null, samKeeps), "Sam", samIncome, IsExpected: false)
    ];

    private static AllocationTargets Targets() => AllocationTargets.None with
    {
        BillsDue = 1_000m, BillsByAccount = new Dictionary<Guid, decimal> { [Shared] = 800m, [Card] = 200m }
    };

    private static AllocationLine Bills() => new(Guid.NewGuid(), AllocationLineKind.Bills, TargetId: null, Name: null,
        AllocationDestination.StaysInAccount, DestinationAccountId: null, AllocationAmount.Suggested, Value: null,
        FullLimit: false);

    private static AllocationLine Remainder() => Bills() with { Kind = AllocationLineKind.Remainder };

    private static AllocationLine Fixed(decimal amount, Guid? toAccount = null) => new(Guid.NewGuid(),
        AllocationLineKind.Elsewhere, TargetId: null, "Line",
        toAccount is null ? AllocationDestination.StaysInAccount : AllocationDestination.Account, toAccount,
        AllocationAmount.Fixed, amount, FullLimit: false);
}
