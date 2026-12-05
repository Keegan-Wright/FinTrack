namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// A category whose spending in a review's period was well away from usual, worth a look.
/// </summary>
public class ReviewHighlight
{
    /// <summary>
    /// The tag or bank category.
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// What was spent on it in the period.
    /// </summary>
    public decimal ThisPeriod { get; init; }

    /// <summary>
    /// What's usually spent on it in a period, the average over the six before.
    /// </summary>
    public decimal Average { get; init; }

    /// <summary>
    /// The change as a whole percentage of the average, null when nothing is usually spent on it.
    /// </summary>
    public int? ChangePercent { get; init; }
}
