using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an asset costs to own, from the transactions marked as its costs and the payments of bills that are. Amounts
/// are positive for a cost, money back takes off. Everyone's costs count, whoever's account they're on.
/// </summary>
public class AssetRunningCosts
{
    /// <summary>
    /// The first day of the last 12 full months.
    /// </summary>
    [Description("The first day of the last 12 full months")]
    public DateOnly From { get; init; }

    /// <summary>
    /// The last day of the last 12 full months.
    /// </summary>
    [Description("The last day of the last 12 full months")]
    public DateOnly To { get; init; }

    /// <summary>
    /// What it cost over the last 12 full months.
    /// </summary>
    [Description("What the asset cost over the last 12 full months")]
    public decimal Total { get; init; }

    /// <summary>
    /// <see cref="Total"/> over 12, to the penny.
    /// </summary>
    [Description("What the asset cost a month on average over the last 12 full months")]
    public decimal MonthlyAverage { get; init; }

    /// <summary>
    /// Each of the last 12 full months, oldest first.
    /// </summary>
    [Description("What the asset cost each month, oldest first")]
    public List<AssetCostMonth> Months { get; init; } = [];

    /// <summary>
    /// The day costs count from in <see cref="SinceTotal"/>, when the user got it or else when it was added.
    /// </summary>
    [Description("The day the total since owning it counts from")]
    public DateOnly Since { get; init; }

    /// <summary>
    /// What it cost from <see cref="Since"/> to today.
    /// </summary>
    [Description("What the asset has cost since the user got it")]
    public decimal SinceTotal { get; init; }

    /// <summary>
    /// How much its value rose over the last 12 full months, less than 0 for a fall. Not a cost, as it depends on the
    /// values typed in. Null when it had no value at the start.
    /// </summary>
    [Description("How much its value rose over the same months, less than 0 for a fall, empty without a value then")]
    public decimal? ValueChange { get; init; }

    /// <summary>
    /// The costs on accounts the user sees, latest first.
    /// </summary>
    [Description("The payments counted as the asset's costs, latest first")]
    public List<AssetCostItem> Payments { get; init; } = [];
}
