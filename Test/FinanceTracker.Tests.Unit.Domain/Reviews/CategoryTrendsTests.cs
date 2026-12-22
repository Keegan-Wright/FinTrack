using FinanceTracker.Domain.Reviews;

namespace FinanceTracker.Tests.Unit.Domain.Reviews;

[Category("Domain")]
public class CategoryTrendsTests
{
    [Test]
    public async Task From_CategoryMissingSomeMonths_AveragesThemAsNothingSpent()
    {
        // Arrange
        Dictionary<string, decimal> thisPeriod = new() { ["Groceries"] = 300m };

        List<IReadOnlyDictionary<string, decimal>> earlier =
        [
            new Dictionary<string, decimal> { ["Groceries"] = 200m },
            new Dictionary<string, decimal>(),
            new Dictionary<string, decimal> { ["Groceries"] = 100m }
        ];

        // Act
        IReadOnlyList<CategoryTrend> trends = CategoryTrends.From(thisPeriod, earlier);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(trends.Count).IsEqualTo(1);
            await Assert.That(trends[0].Average).IsEqualTo(100m);
            await Assert.That(trends[0].Change).IsEqualTo(200m);
            await Assert.That(trends[0].ChangePercent).IsEqualTo(200);
        }
    }

    [Test]
    public async Task From_CategoryOnlyEarlier_ListsItAsNothingSpentNow()
    {
        // Arrange
        List<IReadOnlyDictionary<string, decimal>> earlier = [new Dictionary<string, decimal> { ["Gym"] = 30m }];

        // Act
        IReadOnlyList<CategoryTrend> trends = CategoryTrends.From(new Dictionary<string, decimal>(), earlier);

        // Assert
        await Assert.That(trends).IsEquivalentTo([new CategoryTrend("Gym", 0m, 30m)]);
    }

    [Test]
    public async Task From_NoEarlierPeriods_HasNothingToCompare()
    {
        // Act
        IReadOnlyList<CategoryTrend> trends =
            CategoryTrends.From(new Dictionary<string, decimal> { ["Groceries"] = 300m }, []);

        // Assert
        await Assert.That(trends).IsEmpty();
    }

    [Test]
    public async Task From_SeveralCategories_PutsTheMostSpentFirst()
    {
        // Arrange
        Dictionary<string, decimal> thisPeriod = new() { ["Fuel"] = 80m, ["Groceries"] = 300m, ["Eating out"] = 80m };
        List<IReadOnlyDictionary<string, decimal>> earlier = [new Dictionary<string, decimal>()];

        // Act
        IReadOnlyList<CategoryTrend> trends = CategoryTrends.From(thisPeriod, earlier);

        // Assert
        await Assert.That(trends.Select(static x => x.Category)).IsEquivalentTo(
            ["Groceries", "Eating out", "Fuel"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task ChangePercent_NoAverage_IsNull()
    {
        // Act, Assert
        await Assert.That(new CategoryTrend("Holiday", 400m, 0m).ChangePercent).IsNull();
    }

    [Test]
    [Arguments(130, 100, 30)]
    [Arguments(70, 100, -30)]
    [Arguments(100.5, 100, 1)]
    public async Task ChangePercent_WithAnAverage_RoundsAwayFromZero(decimal thisPeriod, decimal average,
        int percent)
    {
        // Act, Assert
        await Assert.That(new CategoryTrend("Groceries", thisPeriod, average).ChangePercent).IsEqualTo(percent);
    }
}
