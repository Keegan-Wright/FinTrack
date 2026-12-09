using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One part of a split transaction.
/// </summary>
public class TransactionSplitPart
{
    /// <summary>
    /// Signed like the transaction negative for money out.
    /// </summary>
    [Description("The part's amount, signed like the transaction")]
    public required decimal Amount { get; init; }

    /// <summary>
    /// The tag it counts under, null when untagged.
    /// </summary>
    [Description("The tag the part counts under, null for none")]
    public Guid? TagId { get; init; }

    /// <summary>
    /// That tag's name.
    /// </summary>
    [Description("The name of the tag the part counts under")]
    public string? Tag { get; init; }

    /// <summary>
    /// What the part was for.
    /// </summary>
    [Description("What the part was for")]
    public string? Note { get; init; }

    /// <summary>
    /// The household member the part is for, who owes it, null when it's the owner's own.
    /// </summary>
    [Description("The household member the part is for, null when it's the owner's own")]
    public Guid? HouseholdMemberId { get; init; }

    /// <summary>
    /// The household member's name, null when it's the owner's own or they're no longer in the household.
    /// </summary>
    [Description("The household member's name")]
    public string? HouseholdMember { get; init; }
}
