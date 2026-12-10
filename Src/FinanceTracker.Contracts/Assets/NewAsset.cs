using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// An asset to add with its first value, see <c>NewAssetValidator</c>.
/// </summary>
public class NewAsset : SaveAsset
{
    /// <summary>
    /// What it's worth on <see cref="ValuedOn"/>.
    /// </summary>
    [Description("What the asset is worth")]
    public decimal Value { get; set; }

    /// <summary>
    /// The day it's worth <see cref="Value"/>, from when it counts in net worth. Not after today.
    /// </summary>
    [Description("The day the asset is worth that, from when it counts in net worth")]
    public DateOnly ValuedOn { get; set; }
}
