namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// What a savings goal did in a review's period.
/// </summary>
public class ReviewGoal
{
    /// <summary>
    /// The goal.
    /// </summary>
    public Guid SavingsGoalId { get; init; }

    /// <summary>
    /// The goal's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// What went in, less than 0 when more came out.
    /// </summary>
    public decimal PutIn { get; init; }

    /// <summary>
    /// What it had saved at the end of the period.
    /// </summary>
    public decimal Saved { get; init; }

    /// <summary>
    /// What it's saving for.
    /// </summary>
    public decimal Target { get; init; }

    /// <summary>
    /// Whether it reached its target in the period.
    /// </summary>
    public bool Reached { get; init; }
}
