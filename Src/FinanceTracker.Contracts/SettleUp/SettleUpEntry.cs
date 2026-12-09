using System.ComponentModel;

namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// Something that adds to, or takes from, what's owed between the user and someone.
/// </summary>
public class SettleUpEntry
{
    /// <summary>
    /// What it is, from the user's side.
    /// </summary>
    [Description("What it is, from the user's side")]
    public SettleUpEntryKind Kind { get; init; }

    /// <summary>
    /// How much, more than 0.
    /// </summary>
    [Description("How much, more than 0")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The day.
    /// </summary>
    [Description("The day")]
    public DateOnly On { get; init; }

    /// <summary>
    /// What the bank called the payment, null for a settlement by hand.
    /// </summary>
    [Description("What the bank called the payment, empty for a settlement by hand")]
    public string? Description { get; init; }

    /// <summary>
    /// The note on the part or settlement, null for none.
    /// </summary>
    [Description("The note on the part or settlement")]
    public string? Note { get; init; }

    /// <summary>
    /// The user's own payment, null for a settlement by hand or one from the other side.
    /// </summary>
    [Description("The user's own payment, empty for a settlement by hand or one from the other side")]
    public Guid? TransactionId { get; init; }

    /// <summary>
    /// The settlement, null for a shared part.
    /// </summary>
    [Description("The settlement, empty for a shared part")]
    public Guid? SettlementId { get; init; }

    /// <summary>
    /// Whether it's the other person's, from their side, so the user can't change it.
    /// </summary>
    [Description("Whether it's the other person's, from their side")]
    public bool FromTheirSide { get; init; }

    /// <summary>
    /// Whether FinTrack recorded the settlement, the payment being exactly what was owed.
    /// </summary>
    [Description("Whether FinTrack recorded the settlement")]
    public bool Automatic { get; init; }
}
