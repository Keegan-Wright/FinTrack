namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// One month's money in and out in a year in review.
/// </summary>
public class ReviewMonthTotal
{
    /// <summary>
    /// The month, its first day.
    /// </summary>
    public DateOnly Month { get; init; }

    /// <summary>
    /// The money in.
    /// </summary>
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// The money out, above 0.
    /// </summary>
    public decimal MoneyOut { get; init; }
}
