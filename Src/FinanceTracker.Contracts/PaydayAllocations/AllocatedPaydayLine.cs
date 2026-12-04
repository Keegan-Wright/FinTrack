using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// One line of this payday's allocation, worked out.
/// </summary>
public class AllocatedPaydayLine
{
    /// <summary>
    /// The line.
    /// </summary>
    [Description("The line's id")]
    public Guid LineId { get; init; }

    /// <summary>
    /// What it's for.
    /// </summary>
    [Description("What the line is for")]
    public AllocationLineKind Kind { get; init; }

    /// <summary>
    /// Its budget's, goal's or debt's name, or its own, null for bills and the remainder.
    /// </summary>
    [Description("The name of what the line is for, null for bills and what's left")]
    public string? Name { get; init; }

    /// <summary>
    /// Where its money goes.
    /// </summary>
    [Description("Where the line's money goes")]
    public AllocationDestination Destination { get; init; }

    /// <summary>
    /// The account it goes to, for <see cref="AllocationDestination.Account"/>.
    /// </summary>
    [Description("The account the money goes to, only when it goes to an account")]
    public string? DestinationAccountName { get; init; }

    /// <summary>
    /// What it asks for.
    /// </summary>
    [Description("What the line asks for")]
    public decimal Asked { get; init; }

    /// <summary>
    /// What it gets, less than asked when the money runs out.
    /// </summary>
    [Description("What the line gets")]
    public decimal Given { get; init; }

    /// <summary>
    /// How much short of what it asks it is.
    /// </summary>
    [Description("How much short of what it asks the line is")]
    public decimal ShortBy { get; init; }

    /// <summary>
    /// Whether its budget, goal or debt is gone, deleted or no longer shared.
    /// </summary>
    [Description("Whether what the line is for is gone")]
    public bool IsMissing { get; init; }

    /// <summary>
    /// An amount the user set for this payday alone, null when it uses the line's own.
    /// </summary>
    [Description("An amount set for this payday alone, null when the line's own is used")]
    public decimal? AmountThisMonth { get; init; }

    /// <summary>
    /// How far it's got.
    /// </summary>
    [Description("How far the line has got")]
    public AllocationLineProgress Progress { get; init; } = AllocationLineProgress.Waiting;

    /// <summary>
    /// The day its money was seen moving or it was ticked off.
    /// </summary>
    [Description("The day the line's money was seen moving or it was ticked off")]
    public DateOnly? DoneOn { get; init; }
}
