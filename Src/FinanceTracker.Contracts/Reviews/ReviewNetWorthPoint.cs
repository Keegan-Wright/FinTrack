namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// Net worth at the end of a month in a year in review.
/// </summary>
public class ReviewNetWorthPoint
{
    /// <summary>
    /// The day.
    /// </summary>
    public DateOnly Date { get; init; }

    /// <summary>
    /// Net worth that day.
    /// </summary>
    public decimal NetWorth { get; init; }
}
