namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// What was paid off a debt in a review's period.
/// </summary>
public class ReviewDebt
{
    /// <summary>
    /// The debt.
    /// </summary>
    public Guid DebtId { get; init; }

    /// <summary>
    /// The debt's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// What was paid off it.
    /// </summary>
    public decimal Paid { get; init; }

    /// <summary>
    /// What's still owed now.
    /// </summary>
    public decimal Owed { get; init; }

    /// <summary>
    /// Whether it was paid off in the period.
    /// </summary>
    public bool Cleared { get; init; }
}
