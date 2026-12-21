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
}
