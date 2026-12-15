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
            await Assert.That(cut.Markup).Contains("Bills against income");
            await Assert.That(cut.Markup).Contains("20%");
            await Assert.That(cut.Markup).Contains("12%");
            await Assert.That(cut.FindAll(".health__pointers")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_MoreTakenOutOfSavings_SaysSoPlainly()
    {
        // Arrange
        using CultureScope culture = new();
        HealthFigures figures = new() { Months = [Month(11, savingsRate: -11, saved: -465.02m)] };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, figures));

        // Assert
        await Assert.That(cut.Markup).Contains("£465.02 more taken out of savings than put in");
    }

    [Test]
    [Arguments(false, "£300.00 saved of £4,000.00 household income")]
    [Arguments(true, "£300.00 saved of £4,000.00 your income")]
    public async Task Render_HouseholdEarnsMoreThanCameIn_SavedIsOfTheirIncome(bool justMe, string expected)
    {
        // Arrange
        using CultureScope culture = new();
        HealthFigures figures = new()
        {
            Months = [Month(11, savingsRate: 8, income: 4000m)],
            HouseholdIncome = 4000m,
            IncomeIsJustYou = justMe
        };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, figures));

        // Assert
        await Assert.That(cut.Markup).Contains(expected);
    }

    [Test]
    [Arguments(null, 8.5, false, null)]
    [Arguments(3000.0, 8.5, false, "8.5 months with household income coming in")]
    [Arguments(3000.0, null, true, "Your income covers your spending")]
    [Arguments(3000.0, null, false, "Household income covers your spending")]
    public async Task WithIncomeCaption_SaysHowLongWithIncome(double? income, double? months, bool justMe,
        string? expected)
    {
        // Arrange
        using CultureScope culture = new();
        HealthFigures figures = new()
        {
            HouseholdIncome = (decimal?)income, RunwayWithIncome = (decimal?)months, IncomeIsJustYou = justMe
        };

        // Act
        string? caption = HealthTiles.WithIncomeCaption(figures);

        // Assert
        await Assert.That(caption).IsEqualTo(expected);
    }

    [Test]
    public async Task Render_MonthFromPayToPay_ShowsItsDates()
    {
        // Arrange
        using CultureScope culture = new();
        HealthMonth november = new()
        {
            Year = 2026, MonthNumber = 11, Start = new DateOnly(2026, 10, 31), End = new DateOnly(2026, 11, 29),
            MoneyIn = 2000m, Saved = 300m, SavingsRate = 15
        };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p =>
            p.Add(x => x.Figures, new HealthFigures { Months = [november] }));

        // Assert
        await Assert.That(cut.Markup).Contains("31 Oct – 29 Nov, runway as of today");
    }

    [Test]
    public async Task Render_Pointers_AreListed()
    {
        // Arrange
        HealthFigures figures = new()
        {
            Months = [Month(11, savingsRate: 5)],
            Pointers = ["Runway under 3 months", "Saving under 10% of income"]
        };

        // Act
        IRenderedComponent<HealthTiles> cut = Render<HealthTiles>(p => p.Add(x => x.Figures, figures));

        // Assert
        await Assert.That(cut.FindAll(".health__pointers li").Select(static x => x.TextContent.Trim()))
            .IsEquivalentTo(["Runway under 3 months", "Saving under 10% of income"],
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

    private static HealthMonth Month(int month, int savingsRate, decimal saved = 300m, decimal income = 2000m) => new()
    {
        Year = 2026,
        MonthNumber = month,
        Start = new DateOnly(2026, month, 1),
        End = new DateOnly(2026, month, 1).AddMonths(1).AddDays(-1),
        MoneyIn = 2000m,
        Income = income,
        Saved = saved,
        SavingsRate = savingsRate,
        EasyAccess = 4000m,
        SpendingAverage = 1200m,
        Runway = 3.3m,
        Fixed = 400m,
        Flexible = 600m,
        FixedShare = 40,
        BillsToIncome = 20,
        DebtPaid = 240m,
        DebtToIncome = 12
    };
}
