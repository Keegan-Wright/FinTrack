namespace FinanceTracker.Ai.Tools.Assets;

/// <summary>
/// What each of the user's assets costs to own.
/// </summary>
/// <param name="Assets">Each asset, the most costly first.</param>
/// <param name="Link">The assets page.</param>
public sealed record AssetCostList(List<AssetCostSummary> Assets, string Link)
{
    /// <summary>
    /// What to bear in mind about the result.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// More about the asset named, null when none was.
    /// </summary>
    public AssetCostDetails? Details { get; init; }
}
