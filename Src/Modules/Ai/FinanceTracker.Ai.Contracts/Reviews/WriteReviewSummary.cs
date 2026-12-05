namespace FinanceTracker.Ai.Contracts.Reviews;

/// <summary>
/// Which review to write a summary of, a month's or a year's.
/// </summary>
public sealed class WriteReviewSummary
{
    /// <summary>
    /// The year, the year a tax year starts in for one.
    /// </summary>
    public int Year { get; init; }

    /// <summary>
    /// The month the period is named after, 1 to 12, 0 for the year in review.
    /// </summary>
    public int Month { get; init; }

    /// <summary>
    /// Whether a year in review is the tax year.
    /// </summary>
    public bool TaxYear { get; init; }
}
