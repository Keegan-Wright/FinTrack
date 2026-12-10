using System.ComponentModel;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// A transaction linked to an asset, money paid into it or taken out of it.
/// </summary>
public class AssetPaymentItem
{
    /// <summary>
    /// The transaction's id.
    /// </summary>
    [Description("The transaction's id")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// The transaction's description.
    /// </summary>
    [Description("The transaction's description")]
    public required string Description { get; init; }

    /// <summary>
    /// The account the money moved through.
    /// </summary>
    [Description("The account the money moved through")]
    public required string AccountName { get; init; }

    /// <summary>
    /// What it added to the asset's value, negative for money taken out of it.
    /// </summary>
    [Description("What it added to the asset's value, negative for money taken out")]
    public decimal Amount { get; init; }

    /// <summary>
    /// When it happened.
    /// </summary>
    [Description("When it happened")]
    public DateTime PaidAt { get; init; }

    /// <summary>
    /// Who linked it to the asset, a rule or the user.
    /// </summary>
    [Description("Who linked it to the asset")]
    public TransferDecidedBy DecidedBy { get; init; }

    /// <summary>
    /// The rule that linked it, null unless <see cref="DecidedBy"/> is a rule.
    /// </summary>
    [Description("Name of the rule that linked it, for a rule's decision")]
    public string? RuleName { get; init; }
}
