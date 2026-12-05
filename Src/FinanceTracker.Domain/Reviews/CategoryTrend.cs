namespace FinanceTracker.Domain.Reviews;

/// <summary>
/// What was spent on a category in a period, against what it usually is.
/// </summary>
/// <param name="Category">The tag or bank category.</param>
/// <param name="ThisPeriod">What was spent on it in the period, 0 or more.</param>
/// <param name="Average">What was spent on it in an earlier period on average, 0 or more.</param>
public sealed record CategoryTrend(string Category, decimal ThisPeriod, decimal Average)
{
    /// <summary>
    /// How much more than usual was spent, less than 0 for less.
    /// </summary>
    public decimal Change => ThisPeriod - Average;

    /// <summary>
    /// The change as a whole percentage of the average, null when nothing is usually spent on it.
    /// </summary>
    public int? ChangePercent
    {
        get
        {
            if (Average <= 0)
            {
                return null;
            }

            return (int)Math.Round(Change / Average * 100, MidpointRounding.AwayFromZero);
        }
    }
}
