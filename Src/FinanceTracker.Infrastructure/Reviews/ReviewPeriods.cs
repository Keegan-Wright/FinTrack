using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Reviews;

/// <summary>
/// The periods a review compares with, and the filters that read them.
/// </summary>
internal static class ReviewPeriods
{
    /// <summary>
    /// The <paramref name="count"/> periods before <paramref name="period"/>, the one just before first.
    /// </summary>
    /// <param name="calendar">The user's pay calendar.</param>
    /// <param name="period">The period.</param>
    /// <param name="count">How many.</param>
    public static List<PayPeriod> Before(PayCalendar calendar, PayPeriod period, int count)
    {
        List<PayPeriod> earlier = [];
        DateOnly month = new(period.Year, period.Month, 1);

        for (int back = 1; back <= count; back++)
        {
            DateOnly named = month.AddMonths(-back);
            earlier.Add(calendar.Named(named.Year, named.Month));
        }

        return earlier;
    }

    /// <summary>
    /// The transactions from the start of <paramref name="first"/> to the end of <paramref name="last"/>, where the
    /// user is.
    /// </summary>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static FilterTransactions Between(DateOnly first, DateOnly last, TimeZoneInfo timeZone) => new()
    {
        FromDate = StartOfDayUtc(first, timeZone), ToDate = StartOfDayUtc(last.AddDays(1), timeZone).AddTicks(-1)
    };

    /// <summary>
    /// When <paramref name="day"/> starts where the user is, in UTC.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static DateTime StartOfDayUtc(DateOnly day, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), timeZone);
}
