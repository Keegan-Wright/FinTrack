using System.Globalization;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Client.Components.Reviews;

/// <summary>
/// What the year in review page says, beside <see cref="ReviewWording"/>.
/// </summary>
public static class YearReviewText
{
    /// <summary>
    /// The month a UK tax year starts in.
    /// </summary>
    private const int TaxYearMonth = 4;

    /// <summary>
    /// The day a UK tax year starts on.
    /// </summary>
    private const int TaxYearDay = 6;

    /// <summary>
    /// The year <paramref name="day"/> is in, the year a tax year starts in for one.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static int YearContaining(DateOnly day, bool taxYear)
    {
        if (taxYear && day < new DateOnly(day.Year, TaxYearMonth, TaxYearDay))
        {
            return day.Year - 1;
        }

        return day.Year;
    }

    /// <summary>
    /// e.g. <c>6 Apr 2025 – 5 Apr 2026</c>, written like a month's pay period dates.
    /// </summary>
    /// <param name="year">The year.</param>
    public static string Dates(YearInReview year) =>
        $"{year.Start.ToString("d MMM yyyy", CultureInfo.CurrentCulture)} – " +
        $"{year.End.ToString("d MMM yyyy", CultureInfo.CurrentCulture)}";

    /// <summary>
    /// e.g. <c>£2,400.00 a month on average</c>, nothing without months.
    /// </summary>
    /// <param name="total">The year's total.</param>
    /// <param name="months">How many months it's over.</param>
    public static string PerMonth(decimal total, int months)
    {
        if (months == 0)
        {
            return string.Empty;
        }

        decimal average = Math.Round(total / months, 2, MidpointRounding.AwayFromZero);
        return $"{ReviewWording.Money(average)} a month on average";
    }

    /// <summary>
    /// e.g. <c>Most went out in March</c>, null without spending.
    /// </summary>
    /// <param name="month">The month most went out in.</param>
    public static string? BiggestMonth(DateOnly? month)
    {
        if (month is not { } biggest)
        {
            return null;
        }

        return $"Most went out in {biggest.ToString("MMMM", CultureInfo.CurrentCulture)}";
    }

    /// <summary>
    /// e.g. <c>Mar 2026</c>.
    /// </summary>
    /// <param name="month">A day in the month.</param>
    public static string MonthName(DateOnly month) => month.ToString("MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// e.g. <c>Up £4,200.00 since Jan 2026</c>, null with fewer than two points.
    /// </summary>
    /// <param name="points">Net worth at the end of each month.</param>
    public static string? NetWorthChange(IReadOnlyList<ReviewNetWorthPoint> points)
    {
        if (points.Count < 2)
        {
            return null;
        }

        decimal change = points[^1].NetWorth - points[0].NetWorth;
        if (change == 0)
        {
            return $"No change since {MonthName(points[0].Date)}";
        }

        string direction = change > 0 ? "Up" : "Down";
        return $"{direction} {ReviewWording.Money(Math.Abs(change))} since {MonthName(points[0].Date)}";
    }
}
