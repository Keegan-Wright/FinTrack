using System.ComponentModel;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Assets;

/// <summary>
/// Tools for the user's assets.
/// </summary>
/// <param name="assetsService">Reads the assets, the same as the assets pages.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class AssetTools(IAssetsService assetsService, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// How many of an asset's costs a result holds at most.
    /// </summary>
    public const int MostPayments = 20;

    /// <summary>
    /// Goes with every result with assets in it.
    /// </summary>
    private const string Basis =
        "Costs are the last 12 full months and since the user got it, from payments marked as an asset's running " +
        "costs and payments of bills on it. Money back takes off. A payment counts under each of its tags, so tags " +
        "can overlap, a month's total counts it once. A value change isn't a cost. Mortgage payments are never a " +
        "home's costs.";

    /// <summary>
    /// What each of the user's assets costs to own, with more about one when it's named.
    /// </summary>
    /// <param name="name">The asset to give more about.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The costs, or a <see cref="ToolRefusal"/> for an asset the user doesn't have.</returns>
    [AiTool("get_asset_costs")]
    [Description("What each asset, such as a car, costs to own. Named, also its months by tag and payments.")]
    public async Task<object> GetAssetCostsAsync(
        [Description("An asset's name. Leave out for all.")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        List<Asset> assets = [];

        await foreach (Asset asset in assetsService.GetAssetsAsync(cancellationToken))
        {
            assets.Add(asset);
        }

        AssetCostDetails? details = null;

        if (!string.IsNullOrWhiteSpace(name))
        {
            if (NameMatch.Find(assets, name, static x => x.Name) is not { } named)
            {
                return NameMatch.Refuse("asset", name, assets.Select(static x => x.Name));
            }

            details = Details(named);
        }

        List<AssetCostSummary> summaries = assets
            .OrderByDescending(static x => x.RunningCosts.Total)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(Summary)
            .ToList();

        return new AssetCostList(summaries, pageLinks.For(ToolLinks.Assets))
        {
            Note = NoteFor(assets, details),
            Details = details
        };
    }

    /// <summary>
    /// What to say about the result.
    /// </summary>
    /// <param name="assets">The assets.</param>
    /// <param name="details">More about one of them, null for none.</param>
    private static string NoteFor(List<Asset> assets, AssetCostDetails? details)
    {
        if (assets.Count == 0)
        {
            return ToolText.NoneKept("assets");
        }

        if (details is null)
        {
            return Basis;
        }

        return $"{Basis} {ToolText.FromBanks}";
    }

    /// <summary>
    /// One asset's costs in brief.
    /// </summary>
    /// <param name="asset">The asset.</param>
    private static AssetCostSummary Summary(Asset asset)
    {
        AssetRunningCosts costs = asset.RunningCosts;

        return new AssetCostSummary(asset.Name, asset.Kind, costs.From, costs.To, costs.Total, costs.MonthlyAverage,
            costs.Since, costs.SinceTotal, costs.ValueChange);
    }

    /// <summary>
    /// More about one asset's costs, the months with any and its latest payments.
    /// </summary>
    /// <param name="asset">The asset.</param>
    private AssetCostDetails Details(Asset asset)
    {
        AssetRunningCosts costs = asset.RunningCosts;

        List<AssetCostMonth> months = costs.Months
            .Where(static x => x.Total != 0 || x.Tags.Count > 0)
            .ToList();

        List<AssetCostFound> payments = costs.Payments
            .Take(MostPayments)
            .Select(x => new AssetCostFound(x.Description, x.AccountName, x.Amount,
                LocalDay.Of(timeProvider, x.PaidAt), x.BillName))
            .ToList();

        return new AssetCostDetails(asset.Name, months, payments);
    }
}
