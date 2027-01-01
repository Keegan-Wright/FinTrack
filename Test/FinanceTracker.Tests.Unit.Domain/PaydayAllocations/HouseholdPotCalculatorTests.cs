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
