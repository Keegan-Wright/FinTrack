using Bunit;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class HealthTilesTests : ComponentTestBase
{
    [Test]
    public async Task Render_ShowsEachFigureForTheLastMonth_AndTodaysRunway()
    {
        // Arrange
        using CultureScope culture = new();
        HealthFigures figures = new()
        {
            Months =
            [
                Month(10, savingsRate: 8),
                Month(11, savingsRate: 15)
            ],
            EasyAccessNow = 4200m,
            RunwayNow = 3.5m,
            RunwayByNeeds = true
        };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, figures));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("November 2026, runway as of today");
            await Assert.That(cut.Markup).Contains("15%");
            await Assert.That(cut.Markup).Contains("£300.00 saved of £2,000.00 in");
            await Assert.That(cut.Markup).Contains("3.5 months");
            await Assert.That(cut.Markup).Contains("£4,200.00 to hand, needs £1,200.00 a month");
            await Assert.That(cut.Markup).Contains("40% on bills");
            await Assert.That(cut.Markup).Contains("12%");
            await Assert.That(cut.FindAll(".health__pointers")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_Pointers_AreListed()
    {
        // Arrange
        HealthFigures figures = new()
        {
            Months = [Month(11, savingsRate: 5)],
            Pointers = ["Runway under 3 months", "Saving under 10% of money in"]
        };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, figures));

        // Assert
        await Assert.That(cut.FindAll(".health__pointers li").Select(static x => x.TextContent.Trim()))
            .IsEquivalentTo(["Runway under 3 months", "Saving under 10% of money in"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_NoMonths_ShowsNothing()
    {
        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, new HealthFigures()));

        // Assert
        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    [Arguments(null, "–")]
    [Arguments(2.25, "2.3 months")]
    public async Task Months_ReadsToOneDecimalPlace(double? months, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act and assert
        await Assert.That(HealthTiles.Months((decimal?)months)).IsEqualTo(expected);
    }

    private static HealthMonth Month(int month, int savingsRate) => new()
    {
        Year = 2026,
        MonthNumber = month,
        MoneyIn = 2000m,
        Saved = 300m,
        SavingsRate = savingsRate,
        EasyAccess = 4000m,
        SpendingAverage = 1200m,
        Runway = 3.3m,
        Fixed = 400m,
        Flexible = 600m,
        FixedShare = 40,
        DebtPaid = 240m,
        DebtToIncome = 12
    };
}
