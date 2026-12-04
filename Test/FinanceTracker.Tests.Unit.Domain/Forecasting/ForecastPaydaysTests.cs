using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastPaydaysTests
{
    [Test]
    public async Task After_PayOnTheTwentyFifth_GivesEachPaydayAhead()
    {
        // Arrange, paid on the 25th in November
        DateOnly today = new(2026, 12, 4);
        PayCalendar calendar = new(PayPattern.OnDay(25), [new DateOnly(2026, 11, 25)], today);

        // Act
        IReadOnlyList<DateOnly> paydays = ForecastPaydays.After(calendar, today, new DateOnly(2027, 2, 28));

        // Assert, Christmas Day and the weekend move December's and January's pay earlier
        await Assert.That(paydays).IsEquivalentTo(
        [
            PayPattern.OnDay(25).ExpectedFor(2026, 12), PayPattern.OnDay(25).ExpectedFor(2027, 1),
            PayPattern.OnDay(25).ExpectedFor(2027, 2)
        ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task After_CalendarMonths_GivesNothing()
    {
        // Act
        IReadOnlyList<DateOnly> paydays = ForecastPaydays.After(PayCalendar.CalendarMonths, new DateOnly(2026, 12, 4),
            new DateOnly(2027, 3, 4));

        // Assert
        await Assert.That(paydays).IsEmpty();
    }

    [Test]
    public async Task After_PayDueTodayNotIn_ExpectsItTomorrow()
    {
        // Arrange, pay due on the 25th, not seen yet
        DateOnly today = PayPattern.OnDay(25).ExpectedFor(2026, 12);
        PayCalendar calendar = new(PayPattern.OnDay(25), [new DateOnly(2026, 11, 25)], today);

        // Act
        IReadOnlyList<DateOnly> paydays = ForecastPaydays.After(calendar, today, today.AddDays(5));

        // Assert
        await Assert.That(paydays).IsEquivalentTo([today.AddDays(1)]);
    }
}
