using System.ComponentModel;

namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// What's owed between the user and one person, what makes it up, and payments that may settle it.
/// </summary>
public class SettleUpPerson
{
    /// <summary>
    /// The user's household member for them, null when only the other person keeps it, being a linked user who has
    /// the user as one of theirs.
    /// </summary>
    [Description("The user's household member for them, empty when only the other person keeps it")]
    public Guid? HouseholdMemberId { get; init; }

    /// <summary>
    /// Their name.
    /// </summary>
    [Description("Their name")]
    public required string Name { get; init; }

    /// <summary>
    /// What they owe the user, below 0 when the user owes them.
    /// </summary>
    [Description("What they owe the user, below 0 when the user owes them")]
    public decimal Balance { get; init; }

    /// <summary>
    /// Whether they're a linked user, who sees the same balance from their side.
    /// </summary>
    [Description("Whether they're a linked user, who sees the same balance from their side")]
    public bool IsLinked { get; init; }

    /// <summary>
    /// What makes up the balance, newest first.
    /// </summary>
    [Description("What makes up the balance, newest first")]
    public List<SettleUpEntry> Entries { get; init; } = [];

    /// <summary>
    /// Payments that may settle it, oldest first.
    /// </summary>
    [Description("Payments that may settle it, oldest first")]
    public List<SettlementOffer> Offers { get; init; } = [];
}
