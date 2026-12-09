using FinanceTracker.Domain.TaxYears;

namespace FinanceTracker.Tests.Unit.Domain.TaxYears;

[Category("Domain")]
public class TaxYearTests
{
    [Test]
    public async Task StartAndEnd_Are6AprilTo5AprilTheYearAfter()
    {
        // Arrange
        TaxYear year = new(2026);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.Start).IsEqualTo(new DateOnly(2026, 4, 6));
            await Assert.That(year.End).IsEqualTo(new DateOnly(2027, 4, 5));
        }
    }

    [Test]
    [Arguments(2026, 4, 5, 2025)]
    [Arguments(2026, 4, 6, 2026)]
    [Arguments(2026, 1, 1, 2025)]
    [Arguments(2026, 12, 31, 2026)]
    public async Task Containing_GivesTheYearItStartsIn(int year, int month, int day, int expected) =>
        await Assert.That(TaxYear.Containing(new DateOnly(year, month, day)).StartYear).IsEqualTo(expected);

    [Test]
    [Arguments(2026, 4, 6, true)]
    [Arguments(2027, 4, 5, true)]
    [Arguments(2026, 4, 5, false)]
    [Arguments(2027, 4, 6, false)]
    public async Task Contains_IncludesBothEnds(int year, int month, int day, bool expected) =>
        await Assert.That(new TaxYear(2026).Contains(new DateOnly(year, month, day))).IsEqualTo(expected);

    [Test]
    public async Task Previous_IsTheYearBefore() =>
        await Assert.That(new TaxYear(2026).Previous).IsEqualTo(new TaxYear(2025));
}
