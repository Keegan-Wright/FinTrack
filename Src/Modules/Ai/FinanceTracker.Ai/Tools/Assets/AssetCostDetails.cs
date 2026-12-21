using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Ai.Tools.Assets;

/// <summary>
/// More about one asset's costs.
/// </summary>
/// <param name="Name">The asset's name.</param>
/// <param name="Months">Each of the last 12 full months with costs, oldest first, by tag.</param>
/// <param name="Payments">Its latest costs, latest first.</param>
public sealed record AssetCostDetails(string Name, List<AssetCostMonth> Months, List<AssetCostFound> Payments);
