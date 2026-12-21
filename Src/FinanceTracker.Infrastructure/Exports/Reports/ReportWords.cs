using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Trends;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// How the report PDFs say things, as the reports page says them.
/// </summary>
internal static class ReportWords
{
    /// <summary>
    /// e.g. <c>12% above average</c>, or that nothing was spent in the months before.
    /// </summary>
    /// <param name="line">The category's trend.</param>
    public static string AgainstAverage(CategoryTrendLine line)
    {
        if (line.ChangePercent is not { } percent)
        {
            return "New, nothing spent in the months before";
        }

        if (percent == 0)
        {
            return "The same as average";
        }

        if (percent > 0)
        {
            return $"{percent}% above average";
        }

        return $"{-percent}% below average";
    }

    /// <summary>
    /// e.g. <c>the 3 months before</c>, or <c>the month before</c>.
    /// </summary>
    /// <param name="months">How many months.</param>
    public static string MonthsBefore(int months)
    {
        if (months == 1)
        {
            return "the month before";
        }

        return $"the {months} months before";
    }

    /// <summary>
    /// e.g. <c>£12.00 more, up 15%</c>, <c>The same</c>, or that nothing was spent before.
    /// </summary>
    /// <param name="row">The category in both months.</param>
    public static string Change(CategoryComparisonRow row)
    {
        if (row.Change == 0)
        {
            return "The same";
        }

        string amount = Money(Math.Abs(row.Change));
        string direction = row.Change > 0 ? "more" : "less";

        if (row.ChangePercent is not { } percent)
        {
            return $"{amount} {direction}, nothing before";
        }

        string upOrDown = percent > 0 ? "up" : "down";

        return $"{amount} {direction}, {upOrDown} {Math.Abs(percent)}%";
    }

    /// <summary>
    /// e.g. <c>December 2026</c>.
    /// </summary>
    /// <param name="period">The month.</param>
    public static string MonthName(ReportPeriod period) => MonthName(period.Year, period.MonthNumber);

    /// <summary>
    /// e.g. <c>December 2026</c>.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    public static string MonthName(int year, int month) =>
        new DateOnly(year, month, 1).ToString("MMMM yyyy", Culture);

    /// <summary>
    /// e.g. <c>Dec 26</c>, for a chart or a narrow column.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    public static string ShortMonthName(int year, int month) =>
        new DateOnly(year, month, 1).ToString("MMM yy", Culture);

    /// <summary>
    /// e.g. <c>12 visits, last on 5 Dec 2026</c>.
    /// </summary>
    /// <param name="place">The place.</param>
    public static string Visits(PlaceSummary place)
    {
        string day = place.LastVisit.ToString("d MMM yyyy", Culture);

        if (place.Visits == 1)
        {
            return $"1 visit, on {day}";
        }

        return $"{place.Visits.ToString("n0", Culture)} visits, last on {day}";
    }

    /// <summary>
    /// e.g. <c>Payday in 12 days, on Friday 19 December</c>, null when the next payday isn't known.
    /// </summary>
    /// <param name="calendar">The spending calendar.</param>
    public static string? Countdown(SpendingCalendar calendar)
    {
        if (calendar.NextPayday is not { } payday)
        {
            return null;
        }

        string day = payday.ToString("dddd d MMMM", Culture);
        int days = payday.DayNumber - calendar.Today.DayNumber;

        if (days == 1)
        {
            return $"Payday is tomorrow, {day}";
        }

        return $"Payday in {days} days, on {day}";
    }
}
