using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Trends;

namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// How the trends and compare views put changes in spending into words. Plain statements, never advice.
/// </summary>
public static class TrendWords
{
    /// <summary>
    /// A category's last month against its average, e.g. "38% above average".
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
    /// The months an average is over, e.g. "the 3 months before" or "the month before".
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
    /// A number of months, e.g. "6 months" or "1 month".
    /// </summary>
    /// <param name="months">How many months.</param>
    public static string MonthCount(int months)
    {
        if (months == 1)
        {
            return "1 month";
        }

        return $"{months} months";
    }

    /// <summary>
    /// A row's change between the two months, e.g. "£30.00 more, up 33%".
    /// </summary>
    /// <param name="row">The category's two months.</param>
    public static string Change(CategoryComparisonRow row)
    {
        if (row.Change == 0)
        {
            return "The same";
        }

        string amount = CurrencyFormatter.Format(Math.Abs(row.Change));
        string direction = row.Change > 0 ? "more" : "less";

        if (row.ChangePercent is not { } percent)
        {
            return $"{amount} {direction}, nothing before";
        }

        string upOrDown = percent > 0 ? "up" : "down";

        return $"{amount} {direction}, {upOrDown} {Math.Abs(percent)}%";
    }

    /// <summary>
    /// A month's name, e.g. "November 2026".
    /// </summary>
    /// <param name="month">The month, by any day in it.</param>
    public static string MonthName(DateOnly month) =>
        month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// A month's short name, e.g. "Nov 2026", so a chosen month fits a select on a phone.
    /// </summary>
    /// <param name="month">The month, by any day in it.</param>
    public static string ShortMonthName(DateOnly month) =>
        month.ToString("MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// A period's name, e.g. "November 2026".
    /// </summary>
    /// <param name="period">The period.</param>
    public static string MonthName(ReportPeriod period) => MonthName(new DateOnly(period.Year, period.MonthNumber, 1));

    /// <summary>
    /// A period's short name on a chart's axis, e.g. "Nov 26".
    /// </summary>
    /// <param name="period">The period.</param>
    public static string ShortMonthName(ReportPeriod period) =>
        new DateOnly(period.Year, period.MonthNumber, 1).ToString("MMM yy", CultureInfo.CurrentCulture);
}
