namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// What an asset cost to own in a review's period, e.g. a car's fuel, insurance and repairs.
/// </summary>
public class ReviewAssetCost
{
    /// <summary>
    /// The asset.
    /// </summary>
    public Guid AssetId { get; init; }

    /// <summary>
    /// The asset's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// What it cost, less any money back.
    /// </summary>
    public decimal Total { get; init; }
}
