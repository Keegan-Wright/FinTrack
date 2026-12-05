using FinanceTracker.Domain.Reviews;

namespace FinanceTracker.Tests.Unit.Domain.Reviews;

[Category("Domain")]
public class WorthALookTests
{
    [Test]
    public async Task Pick_SmallChanges_LeavesThemOut()
    {
        // Arrange, a big percentage of a small amount and a small percentage of a big one
        List<CategoryTrend> trends = [new("Coffee", 15m, 5m), new("Rent", 1050m, 1000m)];

        // Act, Assert
        await Assert.That(WorthALook.Pick(trends)).IsEmpty();
    }

    [Test]
    public async Task Pick_SpendingNotUsuallySeen_KeepsItOnlyFromTheSmallestNewSpending()
    {
        // Arrange
        List<CategoryTrend> trends = [new("Holiday", 50m, 0m), new("Parking", 49m, 0m)];

        // Act, Assert
        await Assert.That(WorthALook.Pick(trends).Select(static x => x.Category)).IsEquivalentTo(["Holiday"]);
    }

    [Test]
    public async Task Pick_SpendingWellBelowUsual_KeepsIt()
    {
        // Arrange
        List<CategoryTrend> trends = [new("Eating out", 60m, 120m)];

        // Act, Assert
        await Assert.That(WorthALook.Pick(trends).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Pick_MoreThanTheMost_KeepsTheBiggestChanges()
    {
        // Arrange
        List<CategoryTrend> trends =
        [
            new("Fuel", 150m, 100m), new("Groceries", 500m, 300m), new("Eating out", 40m, 120m),
            new("Clothes", 200m, 100m)
        ];

        // Act
        IReadOnlyList<CategoryTrend> picked = WorthALook.Pick(trends);

        // Assert
        await Assert.That(picked.Select(static x => x.Category)).IsEquivalentTo(
            ["Groceries", "Clothes", "Eating out"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
