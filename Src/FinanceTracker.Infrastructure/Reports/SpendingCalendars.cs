using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Builds the calendar heatmap, each day's spending in the filters' dates with the paydays.
/// </summary>
internal static class SpendingCalendars
{
    /// <summary>
    /// How far ahead the next payday is looked for, longer than any pay period.
    /// </summary>
    private const int PaydayLookAheadDays = 62;

    /// <summary>
    /// The calendar for <paramref name="filters"/>. Without a start it begins at <paramref name="firstDay"/>, without
    /// an end it runs to <paramref name="today"/>.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="spending">Each payment's day and amount, more than 0.</param>
    /// <param name="firstDay">The first transaction's day, null when there are none.</param>
    /// <param name="calendar">The user's pay periods.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static SpendingCalendar Build(FilterTransactions filters,
        IEnumerable<(DateOnly Day, decimal Spent)> spending,
        DateOnly? firstDay, PayCalendar calendar, DateOnly today, TimeZoneInfo timeZone)
    {
        DateOnly to = today;

        if (filters.ToDate is { } end)
        {
            to = ReportRange.LocalDay(end, timeZone);
        }

        DateOnly from = firstDay ?? to;

        if (filters.FromDate is { } start)
        {
            from = ReportRange.LocalDay(start, timeZone);
        }

        // A start after the end still gives the end's day
        if (from > to)
        {
            from = to;
        }

        List<SpendingDay> days = spending
            .Where(x => x.Day >= from && x.Day <= to)
            .GroupBy(static x => x.Day)
            .OrderBy(static x => x.Key)
            .Select(static x =>
                new SpendingDay { Date = x.Key, Spent = x.Sum(static y => y.Spent), Payments = x.Count() })
            .ToList();

        return new SpendingCalendar
        {
            From = from,
            To = to,
            Days = days,
            Paydays = [.. Paydays(calendar, from, to)],
            NextPayday = ForecastPaydays.After(calendar, today, today.AddDays(PaydayLookAheadDays))
                .Cast<DateOnly?>()
                .FirstOrDefault(),
            Today = today
        };
    }

    /// <summary>
    /// Each payday from <paramref name="from"/> to <paramref name="to"/>, the first day of each pay period. None
    /// when the periods don't follow pay.
    /// </summary>
    /// <param name="calendar">The user's pay periods.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static List<DateOnly> Paydays(PayCalendar calendar, DateOnly from, DateOnly to)
    {
        List<DateOnly> paydays = [];

        if (!calendar.FollowsPay)
        {
            return paydays;
        }

        PayPeriod period = calendar.Containing(from);

        while (period.Start <= to)
        {
            if (period.Start >= from)
            {
                paydays.Add(period.Start);
            }

            PayPeriod next = calendar.Containing(period.End.AddDays(1));

            if (next.Start <= period.Start)
            {
                break;
            }

            period = next;
        }

        return paydays;
    }
}
