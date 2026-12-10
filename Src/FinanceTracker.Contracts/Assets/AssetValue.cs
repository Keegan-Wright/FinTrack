using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an asset was worth from a day on.
/// </summary>
public class AssetValue
{
    /// <summary>
    /// The day it was worth <see cref="Value"/>.
    /// </summary>
    [Description("The day the asset was worth this")]
    public DateOnly On { get; init; }

    /// <summary>
    /// What it was worth.
    /// </summary>
    [Description("What the asset was worth")]
    public decimal Value { get; init; }
}
