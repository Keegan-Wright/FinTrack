namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// How a one-off budget that ended in a review's period went, e.g. a trip.
/// </summary>
public class ReviewOneOffBudget
{
    /// <summary>
    /// The budget.
    /// </summary>
    public Guid BudgetId { get; init; }

    /// <summary>
    /// The budget's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Its first day.
    /// </summary>
    public DateOnly StartsOn { get; init; }

    /// <summary>
    /// Its last day.
    /// </summary>
    public DateOnly EndsOn { get; init; }

    /// <summary>
    /// What could be spent over all of it.
    /// </summary>
    public decimal Total { get; init; }

    /// <summary>
    /// What was spent over all of it, what was paid before it started included.
    /// </summary>
    public decimal Spent { get; init; }

    /// <summary>
    /// What was left, less than 0 when it went over.
    /// </summary>
    public decimal Left { get; init; }
}
