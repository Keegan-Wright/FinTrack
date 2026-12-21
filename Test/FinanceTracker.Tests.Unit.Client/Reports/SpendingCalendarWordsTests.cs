using System.Globalization;
using FinanceTracker.Client.Components.Reports;
using FinanceTracker.Contracts.Reports.Calendar;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class SpendingCalendarWordsTests
{
    [Test]
    [Arguments(1, "Payday is tomorrow, Thursday 5 November")]
    [Arguments(23, "Payday in 23 days, on Friday 27 November")]
    public async Task Countdown_SaysHowLongUntilPayday(int days, string expected)
    {
        // Arrange
        SpendingCalendar calendar = Calendar(nextPayday: new DateOnly(2026, 11, 4).AddDays(days));

        // Act
        string? text = InEnglish(() => SpendingCalendarWords.Countdown(calendar));

        // Assert
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    public async Task Countdown_NoPay_IsNull()
    {
        // Act
        string? text = SpendingCalendarWords.Countdown(Calendar(nextPayday: null));

        // Assert
        await Assert.That(text).IsNull();
    }

    [Test]
    [Arguments(0, 0, false, "3 October, nothing spent")]
    [Arguments(4, 1, false, "3 October, £4.00 in 1 payment")]
    [Arguments(80, 3, true, "3 October, £80.00 over 3 payments, payday")]
    public async Task DayLabel_SaysWhatWasSpent(int spent, int payments, bool isPayday, string expected)
    {
        // Arrange
        DateOnly date = new(2026, 10, 3);
        SpendingDay? day = null;

        if (payments > 0)
        {
            day = new SpendingDay { Date = date, Spent = spent, Payments = payments };
        }

        // Act
        string label = InEnglish(() => SpendingCalendarWords.DayLabel(date, day, isPayday));

        // Assert
        await Assert.That(label).IsEqualTo(expected);
    }

    [Test]
    public async Task Months_RunNewestFirst_FromTheFirstMonthToTheLast()
    {
        // Arrange
        SpendingCalendar calendar = Calendar(from: new DateOnly(2025, 11, 20), to: new DateOnly(2026, 1, 5));

        // Act
        IReadOnlyList<DateOnly> months = SpendingCalendarWords.Months(calendar);

        // Assert
        await Assert.That(months).IsEquivalentTo(
            [new DateOnly(2026, 1, 1), new DateOnly(2025, 12, 1), new DateOnly(2025, 11, 1)],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task TransactionsLink_FiltersToTheDay()
    {
        // Act
        string link = SpendingCalendarWords.TransactionsLink(new DateOnly(2026, 10, 3));

        // Assert
        await Assert.That(link).IsEqualTo("Transactions#from=2026-10-03&to=2026-10-03");
    }

    private static SpendingCalendar Calendar(DateOnly? nextPayday = null, DateOnly? from = null, DateOnly? to = null) =>
        new()
        {
            From = from ?? new DateOnly(2026, 10, 1),
            To = to ?? new DateOnly(2026, 11, 4),
            Today = new DateOnly(2026, 11, 4),
            NextPayday = nextPayday
        };

    private static T InEnglish<T>(Func<T> act)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-GB");

        try
        {
            return act();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
