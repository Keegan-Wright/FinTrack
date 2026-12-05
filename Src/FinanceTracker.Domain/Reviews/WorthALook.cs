namespace FinanceTracker.Domain.Reviews;

/// <summary>
/// The few biggest changes in spending in a period, the ones worth a look.
/// </summary>
public static class WorthALook
{
    /// <summary>
    /// How many are picked at most.
    /// </summary>
    public const int Most = 3;

    /// <summary>
    /// How far from usual spending has to be, either way, to be noticed.
    /// </summary>
    public const decimal SmallestChange = 20m;

    /// <summary>
    /// How far from usual spending has to be as a percentage of the average, either way, to be noticed.
    /// </summary>
    public const int SmallestChangePercent = 25;

    /// <summary>
    /// What has to be spent on a category nothing is usually spent on for it to be noticed.
    /// </summary>
    public const decimal SmallestNewSpending = 50m;

    /// <summary>
    /// The biggest changes in <paramref name="trends"/>, by how much they changed, at most <see cref="Most"/>.
    /// </summary>
    /// <param name="trends">Each category's spending against its average.</param>
    public static IReadOnlyList<CategoryTrend> Pick(IEnumerable<CategoryTrend> trends)
    {
        ArgumentNullException.ThrowIfNull(trends);

        return trends
            .Where(IsNoticeable)
            .OrderByDescending(static x => Math.Abs(x.Change))
            .ThenBy(static x => x.Category, StringComparer.CurrentCultureIgnoreCase)
            .Take(Most)
            .ToList();
    }

    /// <summary>
    /// Whether a change is big enough to mention.
    /// </summary>
    /// <param name="trend">The category's spending against its average.</param>
    private static bool IsNoticeable(CategoryTrend trend)
    {
        if (Math.Abs(trend.Change) < SmallestChange)
        {
            return false;
        }

        if (trend.ChangePercent is not { } percent)
        {
            return trend.ThisPeriod >= SmallestNewSpending;
        }

        return Math.Abs(percent) >= SmallestChangePercent;
    }
}
