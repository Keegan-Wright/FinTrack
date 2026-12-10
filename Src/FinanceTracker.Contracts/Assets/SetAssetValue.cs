using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an asset is worth from a day on, see <c>SetAssetValueValidator</c>. Replaces a value already given for that
/// day.
/// </summary>
public class SetAssetValue
{
    /// <summary>
    /// What it's worth.
    /// </summary>
    [Description("What the asset is worth")]
    public decimal Value { get; set; }

    /// <summary>
    /// The day it's worth <see cref="Value"/>. Not after today.
    /// </summary>
    [Description("The day the asset is worth that")]
    public DateOnly On { get; set; }
}
