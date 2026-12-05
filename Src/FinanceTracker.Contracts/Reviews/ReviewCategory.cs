namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// What was spent on a category over a year in review.
/// </summary>
public class ReviewCategory
{
    /// <summary>
    /// The tag or bank category.
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// What was spent on it, above 0.
    /// </summary>
    public decimal Spent { get; init; }
}
