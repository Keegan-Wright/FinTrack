using System.ComponentModel;
using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// Which asset a transaction paid money into or took it out of, or is a cost of, and who said so.
/// </summary>
public class TransactionAsset
{
    /// <summary>
    /// The asset, null when the user said it's for none.
    /// </summary>
    [Description("The asset the transaction paid into or took money out of, null when the user said none")]
    public Guid? AssetId { get; init; }

    /// <summary>
    /// The asset's name, null when it's for none.
    /// </summary>
    [Description("Name of the asset")]
    public string? AssetName { get; init; }

    /// <summary>
    /// Whether it changes the asset's value or is a cost of owning it.
    /// </summary>
    [Description("Whether the transaction changes the asset's value or is a cost of owning it")]
    public AssetLinkKind Kind { get; init; }

    /// <summary>
    /// Who decided, a rule or the user.
    /// </summary>
    [Description("Who decided which asset the transaction is for")]
    public TransferDecidedBy DecidedBy { get; init; }

    /// <summary>
    /// The rule that decided, null unless <see cref="DecidedBy"/> is a rule.
    /// </summary>
    [Description("Name of the rule that decided, for a rule's decision")]
    public string? RuleName { get; init; }

    /// <summary>
    /// Whose asset it is, their first and last name, null when it's the user's own.
    /// </summary>
    [Description("Name of whoever the asset belongs to, null when it's the user's own")]
    public string? OwnerName { get; init; }
}
