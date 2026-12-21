using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Ai.Tools.Assets;

/// <summary>
/// What one asset costs to own.
/// </summary>
/// <param name="Name">The asset's name.</param>
/// <param name="Kind">What it is, e.g. Vehicle.</param>
/// <param name="From">The first day of the last 12 full months.</param>
/// <param name="To">The last day of the last 12 full months.</param>
/// <param name="LastTwelveMonths">What it cost over them, less any money back.</param>
/// <param name="MonthlyAverage">What it cost a month on average over them.</param>
/// <param name="Since">The day the user got it, or added it when they haven't said.</param>
/// <param name="SinceThen">What it's cost since <paramref name="Since"/>.</param>
/// <param name="ValueChange">How much its value rose over the same 12 months, less than 0 for a fall, null without a
/// value at the start.</param>
public sealed record AssetCostSummary(string Name, AssetKind Kind, DateOnly From, DateOnly To,
    decimal LastTwelveMonths, decimal MonthlyAverage, DateOnly Since, decimal SinceThen, decimal? ValueChange);
