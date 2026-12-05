using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// One line of the payday allocation for a review's period, and whether it was followed.
/// </summary>
public class ReviewPaydayLine
{
    /// <summary>
    /// What it was for.
    /// </summary>
    public AllocationLineKind Kind { get; init; }

    /// <summary>
    /// Its budget's, goal's or debt's name, or its own, null for bills, yearly costs and what's left.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// What it was given that payday.
    /// </summary>
    public decimal Given { get; init; }

    /// <summary>
    /// How far it got.
    /// </summary>
    public AllocationLineProgress Progress { get; init; }
}
