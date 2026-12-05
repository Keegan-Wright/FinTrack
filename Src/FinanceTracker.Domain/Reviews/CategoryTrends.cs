namespace FinanceTracker.Domain.Reviews;

/// <summary>
/// Each category's spending in a period against its average over the periods before, for the monthly review's worth
/// a look and spending insights' trends.
/// </summary>
public static class CategoryTrends
{
    /// <summary>
    /// How many earlier periods the average is over.
    /// </summary>
    public const int EarlierPeriods = 6;

    /// <summary>
    /// Each category spent on in the period or in any earlier one, by what was spent in the period, most first. A
    /// category with nothing spent in an earlier period counts as 0 there, so one bought once doesn't look usual.
    /// </summary>
    /// <param name="thisPeriod">What was spent on each category in the period, as amounts above 0.</param>
    /// <param name="earlier">What was spent on each category in each earlier period, one entry for each period even
    /// when nothing was spent. None gives no trends, as there's nothing to compare with.</param>
    public static IReadOnlyList<CategoryTrend> From(IReadOnlyDictionary<string, decimal> thisPeriod,
        IReadOnlyList<IReadOnlyDictionary<string, decimal>> earlier)
    {
        ArgumentNullException.ThrowIfNull(thisPeriod);
        ArgumentNullException.ThrowIfNull(earlier);

        if (earlier.Count == 0)
        {
            return [];
        }

        IEnumerable<string> categories = thisPeriod.Keys.Concat(earlier.SelectMany(static x => x.Keys)).Distinct();

        return categories
            .Select(category => new CategoryTrend(category, thisPeriod.GetValueOrDefault(category),
                Pennies(earlier.Sum(x => x.GetValueOrDefault(category)) / earlier.Count)))
            .OrderByDescending(static x => x.ThisPeriod)
            .ThenBy(static x => x.Category, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Rounded to the penny, halves away from zero.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static decimal Pennies(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
