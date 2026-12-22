using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// The dates the inflation report looks at, and the same dates a year earlier when the history goes back that far.
/// </summary>
/// <param name="From">The first day looked at.</param>
/// <param name="To">The last day looked at.</param>
/// <param name="EarlierFrom">The first day a year earlier.</param>
/// <param name="EarlierTo">The last day a year earlier.</param>
/// <param name="HasHistory">Whether there are transactions from the start of the earlier dates.</param>
/// <param name="MonthsCompared">How many full months it looks at, null when the user chose the dates.</param>
internal sealed record InflationPeriods(
    DateOnly From,
    DateOnly To,
    DateOnly EarlierFrom,
    DateOnly EarlierTo,
    bool HasHistory,
    int? MonthsCompared)
{
    /// <summary>
    /// The most months compared when the user chose no dates.
    /// </summary>
    public const int MostMonths = 12;

    /// <summary>
    /// How many days into the earlier dates the first transaction can be, as not every day has one.
    /// </summary>
    public const int HistoryGraceDays = 7;

    /// <summary>
    /// The last day to look at, the filters' end or the end of the month just ended. Never after today, as the year
    /// before would have days this one hasn't had yet.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="today">Today where the user is.</param>
    public static DateOnly LastDay(FilterTransactions filters, PayCalendar calendar, TimeZoneInfo timeZone,
        DateOnly today)
    {
        DateOnly last = ReportRange.Last(filters, calendar, timeZone, today).End;

        if (filters.ToDate is { } to)
        {
            last = ReportRange.LocalDay(to, timeZone);
        }

        return last < today ? last : today;
    }

    /// <summary>
    /// The dates the user chose, or as many of the last full months as also have the same months a year earlier.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="last">The last day to look at, see <see cref="LastDay"/>.</param>
    /// <param name="historyFrom">The day of the first transaction, null without any.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static InflationPeriods Choose(FilterTransactions filters, DateOnly last, DateOnly? historyFrom,
        PayCalendar calendar, TimeZoneInfo timeZone)
    {
        if (filters.FromDate is null && filters.ToDate is null)
        {
            return FullMonths(last, historyFrom, calendar);
        }

        // With only an end chosen, the year up to it
        DateOnly from = last.AddYears(-1).AddDays(1);

        if (filters.FromDate is { } chosen)
        {
            from = ReportRange.LocalDay(chosen, timeZone);
        }

        if (from > last)
        {
            from = last;
        }

        DateOnly earlierFrom = from.AddYears(-1);

        return new InflationPeriods(from, last, earlierFrom, last.AddYears(-1), Reaches(historyFrom, earlierFrom),
            MonthsCompared: null);
    }

    /// <summary>
    /// The full months up to <paramref name="last"/>, dropping the oldest until the same months a year earlier are in
    /// the history.
    /// </summary>
    /// <param name="last">The last day of the last full month.</param>
    /// <param name="historyFrom">The day of the first transaction, null without any.</param>
    /// <param name="calendar">The user's periods.</param>
    private static InflationPeriods FullMonths(DateOnly last, DateOnly? historyFrom, PayCalendar calendar)
    {
        PayPeriod lastMonth = calendar.Containing(last);
        DateOnly earlierTo = calendar.Named(lastMonth.Year - 1, lastMonth.Month).End;

        InflationPeriods periods = Months(MostMonths);

        for (int months = MostMonths - 1; months > 0 && !periods.HasHistory; months--)
        {
            periods = Months(months);
        }

        return periods;

        InflationPeriods Months(int count)
        {
            DateOnly first = new DateOnly(lastMonth.Year, lastMonth.Month, 1).AddMonths(1 - count);
            DateOnly from = calendar.Named(first.Year, first.Month).Start;
            DateOnly earlierFrom = calendar.Named(first.Year - 1, first.Month).Start;

            return new InflationPeriods(from, last, earlierFrom, earlierTo, Reaches(historyFrom, earlierFrom), count);
        }
    }

    /// <summary>
    /// Whether the history starts by <paramref name="day"/>, give or take <see cref="HistoryGraceDays"/>.
    /// </summary>
    /// <param name="historyFrom">The day of the first transaction, null without any.</param>
    /// <param name="day">The day it has to reach.</param>
    private static bool Reaches(DateOnly? historyFrom, DateOnly day) => historyFrom <= day.AddDays(HistoryGraceDays);
}
