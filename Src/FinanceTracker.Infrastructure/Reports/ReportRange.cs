using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Reviews;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// The months in the filters' dates, for the reports that work month by month. Without a start they begin with the
/// first transaction, without an end they stop at the month just ended, as a month still going looks low.
/// </summary>
internal static class ReportRange
{
    /// <summary>
    /// The last month, the one the filters' end falls in. Without an end, the month just ended, or the one the start
    /// falls in when that's later.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="today">Today where the user is.</param>
    public static PayPeriod Last(FilterTransactions filters, PayCalendar calendar, TimeZoneInfo timeZone,
        DateOnly today)
    {
        if (filters.ToDate is { } to)
        {
            return calendar.Containing(LocalDay(to, timeZone));
        }

        PayPeriod justEnded = ReviewPeriods.Before(calendar, calendar.Containing(today), 1)[0];

        if (filters.FromDate is { } from)
        {
            PayPeriod first = calendar.Containing(LocalDay(from, timeZone));

            if (first.Start > justEnded.Start)
            {
                return first;
            }
        }

        return justEnded;
    }

    /// <summary>
    /// The filters to read with. Their own end when they have one, otherwise the end of <paramref name="last"/>.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="last">The last month, see <see cref="Last"/>.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static FilterTransactions ToRead(FilterTransactions filters, PayPeriod last, TimeZoneInfo timeZone)
    {
        if (filters.ToDate is not null)
        {
            return filters;
        }

        return ReportFilters.Between(filters, filters.FromDate,
            ReviewPeriods.StartOfDayUtc(last.End.AddDays(1), timeZone).AddTicks(-1));
    }

    /// <summary>
    /// Every month from the one the filters' start falls in, or the first transaction's, to <paramref name="last"/>,
    /// oldest first.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="last">The last month, see <see cref="Last"/>.</param>
    /// <param name="transactions">The transactions read.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static List<PayPeriod> Months(FilterTransactions filters, PayPeriod last,
        IReadOnlyCollection<ITransactionFacts> transactions, PayCalendar calendar, TimeZoneInfo timeZone)
    {
        PayPeriod first = last;

        if (filters.FromDate is { } from)
        {
            first = calendar.Containing(LocalDay(from, timeZone));
        }
        else if (transactions.Count > 0)
        {
            DateTime oldest = transactions.Min(static x => x.OccurredAt);
            first = calendar.Containing(oldest.LocalDayIn(timeZone));
        }

        List<PayPeriod> months = [];
        PayPeriod month = first;

        while (month.Start <= last.Start)
        {
            months.Add(month);
            month = calendar.Containing(month.End.AddDays(1));
        }

        // A start after the end still gives the end's month
        if (months.Count == 0)
        {
            months.Add(last);
        }

        return months;
    }

    /// <summary>
    /// The day <paramref name="moment"/> falls on where the user is.
    /// </summary>
    public static DateOnly LocalDay(DateTime moment, TimeZoneInfo timeZone) =>
        DateTime.SpecifyKind(moment, DateTimeKind.Utc).LocalDayIn(timeZone);
}
