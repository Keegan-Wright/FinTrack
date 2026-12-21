using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// Which asset a transaction paid money into or took it out of, or is a cost of, as the user says.
/// </summary>
public class PayIntoAsset
{
    /// <summary>
    /// The asset, null when it's for none so rules leave it alone.
    /// </summary>
    [Description("The asset the transaction paid into or took money out of, null when it's for none")]
    public Guid? AssetId { get; set; }

    /// <summary>
    /// Whether it changes the asset's value or is a cost of owning it. Either replaces the other.
    /// </summary>
    [Description("Whether the transaction changes the asset's value or is a cost of owning it")]
    public AssetLinkKind Kind { get; set; }
}
