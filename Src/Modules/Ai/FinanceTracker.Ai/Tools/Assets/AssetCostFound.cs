namespace FinanceTracker.Ai.Tools.Assets;

/// <summary>
/// A payment counted as one of an asset's costs.
/// </summary>
/// <param name="Description">What the bank calls it.</param>
/// <param name="Account">The account it's on.</param>
/// <param name="Amount">What it cost, less than 0 for money back.</param>
/// <param name="Day">The day it was paid.</param>
/// <param name="Bill">The bill it pays that's a cost of the asset, null when the payment itself is marked.</param>
public sealed record AssetCostFound(string Description, string Account, decimal Amount, DateOnly Day, string? Bill);
