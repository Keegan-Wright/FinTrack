using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Builds the comparison of two months from each month's spending by category, see <see cref="CategorySpending"/>.
/// </summary>
internal static class CategoryComparisons
{
    /// <summary>
    /// The name of the row with all the spending.
    /// </summary>
    public const string TotalName = "Total";

    /// <summary>
    /// The month to look at, the one asked for when it's in <paramref name="months"/>, otherwise the last.
    /// </summary>
    /// <param name="months">Every month in the dates, oldest first.</param>
    /// <param name="asked">The month asked for, by a day in it, null for none.</param>
    public static PayPeriod Month(IReadOnlyList<PayPeriod> months, DateOnly? asked) =>
        Find(months, asked) ?? months[^1];

    /// <summary>
    /// The month to compare with, the one asked for when it's in <paramref name="months"/> and isn't
    /// <paramref name="month"/>, otherwise the one before <paramref name="month"/>. Null when there's none before.
    /// </summary>
    /// <param name="months">Every month in the dates, oldest first.</param>
    /// <param name="month">The month looked at.</param>
    /// <param name="asked">The month asked for, by a day in it, null for none.</param>
    public static PayPeriod? Against(IReadOnlyList<PayPeriod> months, PayPeriod month, DateOnly? asked)
    {
        if (Find(months, asked) is { } found && found != month)
        {
            return found;
        }

        int index = months.ToList().IndexOf(month);

        if (index > 0)
        {
            return months[index - 1];
        }

        return null;
    }

    /// <param name="months">Every month in the dates, oldest first.</param>
    /// <param name="month">The month looked at.</param>
    /// <param name="against">The month it's compared with, null for none.</param>
    /// <param name="spending">Each month's spending by category.</param>
    /// <param name="totals">Each month's spending, each transaction once.</param>
    public static CategoryComparison Build(IReadOnlyList<PayPeriod> months, PayPeriod month, PayPeriod? against,
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending,
        IReadOnlyDictionary<PayPeriod, decimal> totals)
    {
        Dictionary<string, decimal> spent = spending.GetValueOrDefault(month) ?? [];
        Dictionary<string, decimal> againstSpent = [];
        decimal againstTotal = 0m;

        if (against is { } other)
        {
            againstSpent = spending.GetValueOrDefault(other) ?? [];
            againstTotal = totals.GetValueOrDefault(other);
        }

        List<CategoryComparisonRow> rows = spent.Keys.Concat(againstSpent.Keys).Distinct()
            .Select(category => new CategoryComparisonRow
            {
                Category = category,
                Spent = spent.GetValueOrDefault(category),
                AgainstSpent = againstSpent.GetValueOrDefault(category)
            })
            .OrderByDescending(static x => Math.Abs(x.Change))
            .ThenBy(static x => x.Category, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new CategoryComparison
        {
            Months = [.. months.Reverse().Select(CategoryTrendLines.ToReportPeriod)],
            Month = CategoryTrendLines.ToReportPeriod(month),
            Against = against is { } period ? CategoryTrendLines.ToReportPeriod(period) : null,
            Total = new CategoryComparisonRow
            {
                Category = TotalName, Spent = totals.GetValueOrDefault(month), AgainstSpent = againstTotal
            },
            Categories = rows
        };
    }

    /// <summary>
    /// The month in <paramref name="months"/> named after <paramref name="asked"/>'s month, null for none.
    /// </summary>
    private static PayPeriod? Find(IReadOnlyList<PayPeriod> months, DateOnly? asked)
    {
        if (asked is not { } day)
        {
            return null;
        }

        foreach (PayPeriod month in months)
        {
            if (month.Year == day.Year && month.Month == day.Month)
            {
                return month;
            }
        }

        return null;
    }
}
