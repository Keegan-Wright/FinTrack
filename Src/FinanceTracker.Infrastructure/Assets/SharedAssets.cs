using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// The assets a user sees. Their own, and those another person chose to share with them, see
/// <see cref="ShareItemType.Asset"/>.
/// </summary>
internal static class SharedAssets
{
    /// <summary>
    /// Every asset <paramref name="userId"/> sees, untracked, their own first.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="justMine">Their Just mine view, which leaves out those shared with them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<List<VisibleItem<Asset>>> ForAsync(FinanceTrackerContext context, Guid userId,
        bool justMine, CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.Assets, userId, ShareItemType.Asset, justMine, cancellationToken);

    /// <summary>
    /// Every asset <paramref name="userId"/> sees, each with what its linked transactions moved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="justMine">Their Just mine view, which leaves out those shared with them.</param>
    /// <param name="timeZone">Where the user is, for the day each moved money.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<ValuedAsset>> ValuedForAsync(FinanceTrackerContext context, Guid userId,
        bool justMine, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<VisibleItem<Asset>> assets = await ForAsync(context, userId, justMine, cancellationToken);
        return await ValuedAsync(context, assets, timeZone, cancellationToken);
    }

    /// <summary>
    /// Each of <paramref name="assets"/> with what its linked transactions moved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets.</param>
    /// <param name="timeZone">Where the user is, for the day each moved money.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<ValuedAsset>> ValuedAsync(FinanceTrackerContext context,
        IReadOnlyList<VisibleItem<Asset>> assets, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<Guid> ids = assets.Select(static x => x.Item.Id).ToList();
        ILookup<Guid, BankTransaction> payments = (await PaymentsAsync(context, ids, cancellationToken))
            .ToLookup(static x => x.AssetPayment!.AssetId!.Value);

        return assets
            .Select(x => new ValuedAsset(x, payments[x.Item.Id].Select(p => AssetMovement.Of(p, timeZone)).ToList()))
            .ToList();
    }

    /// <summary>
    /// Every transaction linked to one of <paramref name="assetIds"/>, untracked, whoever's account it's on. Each
    /// moved money in or out once, so a joint account's hidden copy is left out unless it fills a gap.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assetIds">The assets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<BankTransaction>> PaymentsAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return [];
        }

        IQueryable<Guid> hiddenCopies = context.JointAccounts.Select(static x => x.HiddenAccountId);
        return await context.BankTransactions.AsNoTracking()
            .Where(x => x.AssetPayment != null && x.AssetPayment.AssetId != null &&
                        assetIds.Contains(x.AssetPayment.AssetId.Value))
            .Where(x => x.FillsJointGap || !hiddenCopies.Contains(x.AccountId))
            .ToListAsync(cancellationToken);
    }
}
