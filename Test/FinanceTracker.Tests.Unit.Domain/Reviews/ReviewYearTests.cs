using FinanceTracker.Domain.Reviews;

namespace FinanceTracker.Tests.Unit.Domain.Reviews;

[Category("Domain")]
public class ReviewYearTests
{
    [Test]
    public async Task Starting_CalendarYear_RunsJanuaryToDecember()
    {
        // Act, Assert
        await Assert.That(ReviewYear.Starting(2026, taxYear: false))
            .IsEqualTo(new ReviewYear(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), IsTaxYear: false));
    }

    [Test]
    public async Task Starting_TaxYear_Runs6AprilTo5April()
    {
        // Act, Assert
        await Assert.That(ReviewYear.Starting(2026, taxYear: true))
            .IsEqualTo(new ReviewYear(new DateOnly(2026, 4, 6), new DateOnly(2027, 4, 5), IsTaxYear: true));
    }

    [Test]
    [Arguments(2026, 4, 5, 2025)]
    [Arguments(2026, 4, 6, 2026)]
    [Arguments(2026, 1, 1, 2025)]
    public async Task Containing_TaxYear_StartsIn6April(int year, int month, int day, int startsIn)
    {
        // Act, Assert
        await Assert.That(ReviewYear.Containing(new DateOnly(year, month, day), taxYear: true).Start.Year)
            .IsEqualTo(startsIn);
    }

    [Test]
    public async Task LastEnded_NewYearsDay_IsTheYearBefore()
    {
        // Act
        ReviewYear ended = ReviewYear.LastEnded(new DateOnly(2027, 1, 1), taxYear: false);

        // Assert
        await Assert.That(ended.End).IsEqualTo(new DateOnly(2026, 12, 31));
    }

    [Test]
    public async Task LastEnded_6April_IsTheTaxYearJustEnded()
    {
        // Act
        ReviewYear ended = ReviewYear.LastEnded(new DateOnly(2027, 4, 6), taxYear: true);

        // Assert
        await Assert.That(ended).IsEqualTo(ReviewYear.Starting(2026, taxYear: true));
    }
}
