namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// One of the biggest amounts spent in a review's period.
/// </summary>
public class ReviewTransaction
{
    /// <summary>
    /// The transaction.
    /// </summary>
    public Guid TransactionId { get; init; }

    /// <summary>
    /// What the bank calls it.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// What was spent, above 0.
    /// </summary>
    public decimal Amount { get; init; }

    /// <summary>
    /// When it was spent.
    /// </summary>
    public DateTime On { get; init; }

    /// <summary>
    /// The account it came out of.
    /// </summary>
    public required string AccountName { get; init; }
}
