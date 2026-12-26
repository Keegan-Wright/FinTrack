using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.NetWorth.Projections;

namespace FinanceTracker.Tests.Unit.Domain.NetWorth.Projections;

[Category("Domain")]
public class ProjectionSettingsTests
{
    [Test]
    public async Task New_StartsAtSixtySevenAndTwoPercentFollowingInflation()
    {
        // Act
        ProjectionSettings settings = new(Guid.NewGuid());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.BornIn).IsNull();
            await Assert.That(settings.TargetAge).IsEqualTo(67);
            await Assert.That(settings.Inflation).IsEqualTo(2m);
            await Assert.That(settings.GrowthRates.For(AssetKind.Pension)).IsNull();
            await Assert.That(settings.AddFreedPayments).IsTrue();
        }
    }

    [Test]
    public async Task ChangeAges_ADayInTheMonth_KeepsTheMonth()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeAges(new DateOnly(1990, 6, 17), 60);

        // Assert
        await Assert.That(settings.BornIn).IsEqualTo(new DateOnly(1990, 6, 1));
    }

    [Test]
    [Arguments(17)]
    [Arguments(101)]
    public async Task ChangeAges_OutOfRange_Throws(int targetAge)
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act & Assert
        await Assert.That(() => settings.ChangeAges(null, targetAge)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task ChangeGrowth_InflationOutOfRange_Throws()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act & Assert
        await Assert.That(() => settings.ChangeGrowth(21, ProjectionGrowthRates.FollowingInflation))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ChangeAddedRises_KeepsTheChoice(bool rises)
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeAddedRises(rises);

        // Assert
        await Assert.That(settings.AddedStaysLevel).IsEqualTo(!rises);
    }

    [Test]
    public async Task ChangeSwings_OnlySomeChosen_LeavesTheRestAtTheirStartingFigures()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeSwings(ProjectionSwings.AsTheyStart with { Pension = 0 });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.Swings.For(AssetKind.Pension)).IsEqualTo(0m);
            await Assert.That(settings.Swings.For(AssetKind.Investments)).IsEqualTo(15m);
        }
    }

    [Test]
    public async Task ChangeSwings_TooLarge_Throws()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act & Assert
        await Assert.That(() => settings.ChangeSwings(ProjectionSwings.AsTheyStart with { Cash = 51 }))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task ChangeGoal_ThenNone_ClearsIt()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());
        ProjectionGoal goal = new(500_000m, 60, LeavesHomeOut: true);

        // Act
        settings.ChangeGoal(goal);
        ProjectionGoal? set = settings.Goal;
        settings.ChangeGoal(null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(set).IsEqualTo(goal);
            await Assert.That(settings.Goal).IsNull();
        }
    }

    [Test]
    public async Task ChangeWithdrawals_InAnyOrder_KeepsThemSoonestFirst()
    {
        // Arrange
        ProjectionSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeWithdrawals(
        [
            new ProjectionWithdrawal("Tax-free cash", 40_000m, 57, AssetKind.Pension, true),
            new ProjectionWithdrawal("Deposit", 20_000m, 40, AssetKind.Cash, false)
        ]);

        // Assert
        await Assert.That(settings.Withdrawals.Select(static x => x.Age)).IsEquivalentTo([40, 57],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
