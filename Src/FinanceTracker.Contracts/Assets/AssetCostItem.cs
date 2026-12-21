using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// A transaction counted as a cost of an asset, marked as one or paying a bill that is.
/// </summary>
public class AssetCostItem : AssetPaymentItem
{
    /// <summary>
    /// The bill it pays that's a cost of the asset, null when the transaction itself is marked as a cost.
    /// </summary>
    [Description("The bill it pays that's a cost of the asset, empty when the payment itself is marked")]
    public string? BillName { get; init; }
}
