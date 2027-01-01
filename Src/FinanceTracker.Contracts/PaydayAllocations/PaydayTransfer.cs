using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// One transfer to make to share out the household's pay.
/// </summary>
public class PaydayTransfer
{
    /// <summary>
    /// What identifies it this payday.
    /// </summary>
    [Description("The transfer's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// Which step it is.
    /// </summary>
    [Description("Which step the transfer is")]
    public PaydayTransferKind Kind { get; init; }

    /// <summary>
    /// Who's paying in, for <see cref="PaydayTransferKind.PayIn"/>.
    /// </summary>
    [Description("Who's paying in, only for someone paying in")]
    public string? PersonName { get; init; }

    /// <summary>
    /// The account it leaves, null when FinTrack doesn't see it.
    /// </summary>
    [Description("The account it leaves, null when FinTrack doesn't see it")]
    public Guid? FromAccountId { get; init; }

    /// <summary>
    /// The name of the account it leaves.
    /// </summary>
    [Description("The name of the account it leaves")]
    public string? FromAccountName { get; init; }

    /// <summary>
    /// The account it goes to, null when FinTrack doesn't see it.
    /// </summary>
    [Description("The account it goes to, null when FinTrack doesn't see it")]
    public Guid? ToAccountId { get; init; }

    /// <summary>
    /// The name of the account it goes to.
    /// </summary>
    [Description("The name of the account it goes to")]
    public string? ToAccountName { get; init; }

    /// <summary>
    /// The bank the account it goes to is with.
    /// </summary>
    [Description("The bank the account it goes to is with")]
    public string? ToBankName { get; init; }

    /// <summary>
    /// How much to move.
    /// </summary>
    [Description("How much to move")]
    public decimal Amount { get; init; }

    /// <summary>
    /// How much of it has been seen moving.
    /// </summary>
    [Description("How much of it has been seen moving")]
    public decimal Moved { get; init; }

    /// <summary>
    /// What it's for, empty for someone paying in or the rest moving on.
    /// </summary>
    [Description("What it's for")]
    public List<PaydayTransferPart> For { get; init; } = [];

    /// <summary>
    /// How far it's got.
    /// </summary>
    [Description("How far the transfer has got")]
    public AllocationLineProgress Progress { get; init; } = AllocationLineProgress.Waiting;

    /// <summary>
    /// The day it was all seen moving or ticked off.
    /// </summary>
    [Description("The day it was all seen moving or ticked off")]
    public DateOnly? DoneOn { get; init; }
}
