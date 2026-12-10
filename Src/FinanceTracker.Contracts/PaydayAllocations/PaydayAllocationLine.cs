using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// One line of a payday allocation. Lines are filled in order, the first first.
/// </summary>
public class PaydayAllocationLine
{
    /// <summary>
    /// What identifies it, kept from one payday to the next. Empty for a new line, which is given one when saved.
    /// </summary>
    [Description("The line's id, empty for a new line")]
    public Guid Id { get; set; }

    /// <summary>
    /// What it's for.
    /// </summary>
    [Description("What the line is for")]
    public AllocationLineKind Kind { get; set; } = AllocationLineKind.Budget;

    /// <summary>
    /// The budget, savings goal or debt it's for, or for <see cref="AllocationLineKind.Elsewhere"/> the asset its money
    /// goes into, if any. Null for other kinds.
    /// </summary>
    [Description("The budget, savings goal or debt the line is for, or the asset a line going elsewhere pays into")]
    public Guid? TargetId { get; set; }

    /// <summary>
    /// What the user calls it, needed for <see cref="AllocationLineKind.Elsewhere"/>.
    /// </summary>
    [Description("The line's name, needed for money going elsewhere")]
    public string? Name { get; set; }

    /// <summary>
    /// Where its money goes.
    /// </summary>
    [Description("Where the line's money goes")]
    public AllocationDestination Destination { get; set; } = AllocationDestination.StaysInAccount;

    /// <summary>
    /// The account for <see cref="AllocationDestination.Account"/>, otherwise null.
    /// </summary>
    [Description("The account the money goes to, only when it goes to an account")]
    public Guid? DestinationAccountId { get; set; }

    /// <summary>
    /// How its amount is set.
    /// </summary>
    [Description("How the line's amount is set")]
    public AllocationAmount Amount { get; set; } = AllocationAmount.Suggested;

    /// <summary>
    /// The amount for <see cref="AllocationAmount.Fixed"/>, or the percentage for
    /// <see cref="AllocationAmount.Percent"/>, otherwise null.
    /// </summary>
    [Description("The set amount, or the percentage, otherwise null")]
    public decimal? Value { get; set; }

    /// <summary>
    /// For a budget, whether to ask for its whole limit rather than less what rollover carries in.
    /// </summary>
    [Description("For a budget, whether to ask for its whole limit rather than less what's carried in")]
    public bool FullLimit { get; set; }
}
