using FinanceTracker.Contracts.Reports.Calendar;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class HeatmapScaleTests
{
    [Test]
    [Arguments(0, 0)]
    [Arguments(-5, 0)]
    [Arguments(1, 1)]
    [Arguments(2, 1)]
    [Arguments(3, 2)]
    [Arguments(5, 3)]
    [Arguments(7, 4)]
    [Arguments(500, 4)]
    public async Task LevelOf_SplitsTheDaysIntoFourShares(int spent, int expected)
    {
        // Arrange, two days in each share
        HeatmapScale scale = new([1m, 2m, 3m, 4m, 5m, 6m, 7m, 100m]);

        // Act
        int level = scale.LevelOf(spent);

        // Assert
        await Assert.That(level).IsEqualTo(expected);
    }

    [Test]
    public async Task LevelOf_OneBigDay_DoesntWashOutTheRest()
    {
        // Arrange
        HeatmapScale scale = new([5m, 6m, 7m, 8m, 9m, 10m, 11m, 2000m]);

        // Act
        int level = scale.LevelOf(10m);

        // Assert
        await Assert.That(level).IsEqualTo(3);
    }

    [Test]
    public async Task LevelOf_EveryDayTheSame_IsTheDarkestShade()
    {
        // Arrange
        HeatmapScale scale = new([5m, 5m, 5m]);

        // Act
        int level = scale.LevelOf(5m);

        // Assert
        await Assert.That(level).IsEqualTo(HeatmapScale.Levels);
    }

    [Test]
    public async Task LevelOf_TwoDays_TheBiggerIsTheDarkest()
    {
        // Arrange
        HeatmapScale scale = new([4m, 80m]);

        // Act
        int smaller = scale.LevelOf(4m);
        int bigger = scale.LevelOf(80m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(smaller).IsEqualTo(2);
            await Assert.That(bigger).IsEqualTo(HeatmapScale.Levels);
        }
    }

    [Test]
    public async Task Tops_AreTheMostADayAtEachLevelSpent()
    {
        // Arrange
        HeatmapScale scale = new([1m, 2m, 3m, 4m, 5m, 6m, 7m, 100m]);

        // Act
        IReadOnlyList<decimal> tops = scale.Tops;

        // Assert
        await Assert.That(tops).IsEquivalentTo([2m, 4m, 6m, 100m],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task LevelOf_NoSpendingAtAll_IsLevelZeroForNothing()
    {
        // Arrange
        HeatmapScale scale = new([]);

        // Act
        int level = scale.LevelOf(0m);

        // Assert
        await Assert.That(level).IsEqualTo(0);
    }
}
