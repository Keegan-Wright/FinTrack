using FinanceTracker.Client.Components.Reviews;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Tests.Unit.Client.Reviews;

public class YearReviewTextTests
{
    [Test]
    [Arguments(2026, 4, 5, true, 2025)]
    [Arguments(2026, 4, 6, true, 2026)]
    [Arguments(2026, 4, 5, false, 2026)]
    public async Task YearContaining_StartsTheTaxYearOn6April(int year, int month, int day, bool taxYear,
        int expected)
    {
        // Act, Assert
        await Assert.That(YearReviewText.YearContaining(new DateOnly(year, month, day), taxYear)).IsEqualTo(expected);
    }

    [Test]
    public async Task PerMonth_SomeMonths_AveragesThem()
    {
        // Arrange
        using CultureScope culture = new();

        // Act, Assert
        await Assert.That(YearReviewText.PerMonth(7200m, 3)).IsEqualTo("£2,400.00 a month on average");
    }

    [Test]
    public async Task PerMonth_NoMonths_SaysNothing()
    {
        // Act, Assert
        await Assert.That(YearReviewText.PerMonth(0m, 0)).IsEmpty();
    }

    [Test]
    public async Task NetWorthChange_FirstToLastMonth_SaysTheChangeSinceTheFirst()
    {
        // Arrange
        using CultureScope culture = new();

        List<ReviewNetWorthPoint> points =
        [
            new() { Date = new DateOnly(2026, 1, 31), NetWorth = 10000m },
            new() { Date = new DateOnly(2026, 6, 30), NetWorth = 9500m }
        ];

        // Act, Assert
        await Assert.That(YearReviewText.NetWorthChange(points)).IsEqualTo("Down £500.00 since Jan 2026");
    }

    [Test]
    public async Task Dates_TaxYear_AreWrittenLikeAPayPeriod()
    {
        // Arrange
        using CultureScope culture = new();

        YearInReview year =
            new() { Start = new DateOnly(2025, 4, 6), End = new DateOnly(2026, 4, 5), IsTaxYear = true };

        // Act, Assert
        await Assert.That(YearReviewText.Dates(year)).IsEqualTo("6 Apr 2025 – 5 Apr 2026");
    }
}
