namespace FinanceTracker.Domain.Rules;

/// <summary>
/// What a <see cref="RuleAction"/> does to a matching transaction.
/// </summary>
public enum RuleActionType
{
    /// <summary>
    /// Adds a tag. Tags from every matching rule are added.
    /// </summary>
    AddTag = 1,

    /// <summary>
    /// Decides it's money moved between the user's own accounts, with no partner. The first matching rule to decide
    /// wins.
    /// </summary>
    MarkAsTransfer = 2,

    /// <summary>
    /// Decides it counts as income or spending. The first matching rule to decide wins.
    /// </summary>
    MarkNotATransfer = 3,

    /// <summary>
    /// Hides one of the bank's classifications, every matching rule's are hidden.
    /// </summary>
    HideClassification = 4,

    /// <summary>
    /// Decides it pays a bill. The first matching rule to decide wins.
    /// </summary>
    PayBill = 5,

    /// <summary>
    /// Decides it pays off a debt. The first matching rule to decide wins.
    /// </summary>
    PayDebt = 6,

    /// <summary>
    /// One part of splitting it by percentages, with a tag and a household member when given. A rule's parts add up to
    /// 100%. The first matching rule to split it wins.
    /// </summary>
    SplitPart = 7,

    /// <summary>
    /// Gives it a note. The first matching rule with a note wins.
    /// </summary>
    AddNote = 8,

    /// <summary>
    /// Decides it's money paid into an asset, or taken out of one. The first matching rule to decide wins.
    /// </summary>
    PayIntoAsset = 9,

    /// <summary>
    /// Says which household member it belongs to. Only the owner's own rules can, and the first matching one to say
    /// wins.
    /// </summary>
    BelongTo = 10,

    /// <summary>
    /// Decides it's a cost of owning an asset, which leaves the asset's value alone. The first matching rule to decide
    /// an asset, this or <see cref="PayIntoAsset"/>, wins.
    /// </summary>
    AssetCost = 11
}
