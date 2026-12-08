using System.Globalization;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Reports.Groups;

namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// The figures and words the needs and wants view shows for a month.
/// </summary>
public static class TagGroupFigures
{
    /// <summary>
    /// What went on <paramref name="group"/> in <paramref name="month"/>.
    /// </summary>
    /// <param name="month">The month.</param>
    /// <param name="group">The group.</param>
    public static decimal Amount(TagGroupReportMonth month, TagGroup group) => group switch
    {
        TagGroup.Need => month.Needs,
        TagGroup.Want => month.Wants,
        _ => month.Savings
    };

    /// <summary>
    /// The share of money in the user aims to put towards <paramref name="group"/>, in percent.
    /// </summary>
    /// <param name="split">The user's split.</param>
    /// <param name="group">The group.</param>
    public static int Aim(TagGroupSplit split, TagGroup group) => group switch
    {
        TagGroup.Need => split.Needs,
        TagGroup.Want => split.Wants,
        _ => split.Savings
    };

    /// <summary>
    /// <paramref name="amount"/> as a whole percent of <paramref name="month"/>'s money in, null when nothing came in.
    /// </summary>
    /// <param name="month">The month.</param>
    /// <param name="amount">The amount.</param>
    public static int? ShareOfMoneyIn(TagGroupReportMonth month, decimal amount)
    {
        if (month.MoneyIn <= 0)
        {
            return null;
        }

        return (int)Math.Round(amount / month.MoneyIn * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The split as it's usually written, e.g. "50/30/20".
    /// </summary>
    /// <param name="split">The user's split.</param>
    public static string SplitText(TagGroupSplit split) => $"{split.Needs}/{split.Wants}/{split.Savings}";

    /// <summary>
    /// The month's name, e.g. "November 2026".
    /// </summary>
    /// <param name="month">The month.</param>
    public static string MonthName(TagGroupReportMonth month) =>
        new DateOnly(month.Year, month.MonthNumber, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// The month's name on the chart's axis, e.g. "Nov 26".
    /// </summary>
    /// <param name="month">The month.</param>
    public static string ShortMonthName(TagGroupReportMonth month) =>
        new DateOnly(month.Year, month.MonthNumber, 1).ToString("MMM yy", CultureInfo.CurrentCulture);
}
