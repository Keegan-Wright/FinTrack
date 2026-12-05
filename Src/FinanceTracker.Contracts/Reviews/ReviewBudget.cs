namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// How a budget ended a review's period.
/// </summary>
public class ReviewBudget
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
    /// What it had to spend, its limit with anything carried in.
    /// </summary>
    public decimal Available { get; init; }

    /// <summary>
    /// What was spent.
    /// </summary>
    public decimal Spent { get; init; }

    /// <summary>
    /// What was left, less than 0 when it went over.
    /// </summary>
    public decimal Left { get; init; }

    /// <summary>
    /// What it carried in from the period before, less than 0 for overspending.
    /// </summary>
    public decimal CarriedIn { get; init; }
}
