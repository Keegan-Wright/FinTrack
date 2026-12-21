using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an asset cost in one month, by tag.
/// </summary>
public class AssetCostMonth
{
    /// <summary>
    /// The month's first day.
    /// </summary>
    [Description("The first day of the month")]
    public DateOnly Month { get; init; }

    /// <summary>
    /// What it cost, less any money back, each payment once.
    /// </summary>
    [Description("What the asset cost in the month, less any money back")]
    public decimal Total { get; init; }

    /// <summary>
    /// By tag, the most first.
    /// </summary>
    [Description("What it cost by tag, the most first")]
    public List<AssetCostTag> Tags { get; init; } = [];
}
