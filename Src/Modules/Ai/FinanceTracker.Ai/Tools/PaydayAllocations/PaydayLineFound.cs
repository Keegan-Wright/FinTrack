using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Ai.Tools.PaydayAllocations;

/// <summary>
/// One line of the user's payday allocation, worked out for this payday.
/// </summary>
/// <param name="Position">Where it comes, 1 for the top line, which is filled first.</param>
/// <param name="Line">What it's called, e.g. a budget's name or Bills due before next payday.</param>
/// <param name="Kind">What it's for.</param>
/// <param name="GoesTo">Where its money goes, e.g. To Holiday saver or Stays in Current account.</param>
/// <param name="Asked">What it asks for.</param>
/// <param name="Given">What it gets from this payday's money.</param>
/// <param name="Progress">How far it's got. Waiting, NothingToMove, Seen or ByHand.</param>
public sealed record PaydayLineFound(int Position, string Line, AllocationLineKind Kind, string GoesTo,
    decimal Asked, decimal Given, AllocationLineProgress Progress)
{
    /// <summary>
    /// How much short of what it asks it is, null when it gets it all.
    /// </summary>
    public decimal? ShortBy { get; init; }

    /// <summary>
    /// The day its money was seen moving or it was ticked off, null while it's waiting.
    /// </summary>
    public DateOnly? DoneOn { get; init; }

    /// <summary>
    /// Whether the user set its amount for this payday alone.
    /// </summary>
    public bool AmountForThisPaydayOnly { get; init; }

    /// <summary>
    /// Whether the budget, goal or debt it was for is gone, so it asks for nothing.
    /// </summary>
    public bool IsMissing { get; init; }
}
