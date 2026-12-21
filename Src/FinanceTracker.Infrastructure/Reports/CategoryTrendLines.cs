using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Reviews;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Builds the trends report from each month's spending by category, see <see cref="CategorySpending"/>.
/// </summary>
internal static class CategoryTrendLines
{
    /// <summary>
    /// The report over <paramref name="months"/>. Each month's average is over the
    /// <paramref name="averageMonths"/> before it, fewer near the start, as earlier months aren't in the dates.
    /// </summary>
    /// <param name="months">Every month in the dates, oldest first.</param>
    /// <param name="spending">Each month's spending by category.</param>
    /// <param name="averageMonths">How many months before each month its average is over, at most.</param>
    public static CategoryTrendsReport Build(IReadOnlyList<PayPeriod> months,
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending, int averageMonths)
    {
        // Nothing to compare the only month with
        if (months.Count < 2)
        {
            return new CategoryTrendsReport
            {
                Months = [.. months.Select(ToReportPeriod)], AverageMonths = averageMonths
            };
        }

        List<Dictionary<string, CategoryTrend>> trendsByMonth = [];

        for (int index = 0; index < months.Count; index++)
        {
            trendsByMonth.Add(CategoryTrends.From(SpentIn(spending, months[index]),
                    Before(months, index, averageMonths, spending))
                .ToDictionary(static x => x.Category));
        }

        IEnumerable<string> categories = months.SelectMany(x => SpentIn(spending, x).Keys).Distinct();
        List<CategoryTrendLine> lines = [];

        foreach (string category in categories)
        {
            CategoryTrend latest = Trend(trendsByMonth[^1], category, SpentIn(spending, months[^1]));

            lines.Add(new CategoryTrendLine
            {
                Category = category,
                Spent = [.. months.Select(x => SpentIn(spending, x).GetValueOrDefault(category))],
                Average = [.. trendsByMonth.Select((trends, index) => AverageIn(trends, index, category))],
                Change = latest.Change,
                ChangePercent = latest.ChangePercent
            });
        }

        return new CategoryTrendsReport
        {
            Months = [.. months.Select(ToReportPeriod)],
            AverageMonths = averageMonths,
            Categories =
            [
                .. lines.OrderByDescending(static x => Math.Abs(x.Change))
                    .ThenBy(static x => x.Category, StringComparer.CurrentCultureIgnoreCase)
            ]
        };
    }

    /// <summary>
    /// The period as the API gives it.
    /// </summary>
    /// <param name="period">The period.</param>
    public static ReportPeriod ToReportPeriod(PayPeriod period) => new()
    {
        Year = period.Year, MonthNumber = period.Month, Start = period.Start, End = period.End
    };

    /// <summary>
    /// The spending in up to <paramref name="count"/> months before the one at <paramref name="index"/>, the one
    /// just before first. None for the first month.
    /// </summary>
    private static List<IReadOnlyDictionary<string, decimal>> Before(IReadOnlyList<PayPeriod> months, int index,
        int count, IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending)
    {
        List<IReadOnlyDictionary<string, decimal>> earlier = [];
        for (int back = 1; back <= count && index - back >= 0; back++)
        {
            earlier.Add(SpentIn(spending, months[index - back]));
        }

        return earlier;
    }

    /// <summary>
    /// A month's average for <paramref name="category"/>. Null for the first month, 0 when nothing was spent on it
    /// in the months before.
    /// </summary>
    private static decimal? AverageIn(Dictionary<string, CategoryTrend> trends, int index, string category)
    {
        if (index == 0)
        {
            return null;
        }

        return trends.GetValueOrDefault(category)?.Average ?? 0m;
    }

    /// <summary>
    /// A month's trend for <paramref name="category"/>, with an average of 0 when it isn't there.
    /// </summary>
    private static CategoryTrend Trend(Dictionary<string, CategoryTrend> trends, string category,
        Dictionary<string, decimal> spent) =>
        trends.GetValueOrDefault(category) ?? new CategoryTrend(category, spent.GetValueOrDefault(category), 0m);

    /// <summary>
    /// A month's spending by category, none when nothing was spent in it.
    /// </summary>
    private static Dictionary<string, decimal> SpentIn(
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending, PayPeriod period)
    {
        if (spending.TryGetValue(period, out Dictionary<string, decimal>? spent))
        {
            return spent;
        }

        return [];
    }
}
