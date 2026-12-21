using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an asset cost in a month under one tag, or the bank's category for a payment without one.
/// </summary>
public class AssetCostTag
{
    /// <summary>
    /// The tag, the bank's category, or Untagged.
    /// </summary>
    [Description("The tag, the bank's category for a payment without one, or Untagged")]
    public required string Tag { get; init; }

    /// <summary>
    /// What it cost, less any money back. A payment with two tags counts under both.
    /// </summary>
    [Description("What it cost under the tag, less any money back")]
    public decimal Amount { get; init; }
}
