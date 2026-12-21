using FinanceTracker.Contracts;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// The assets a user sees. Their own, and those another person chose to share with them, see
/// <see cref="ShareItemType.Asset"/>. Each with what moved into or out of it, through linked transactions and payday
/// allocation lines tied to it.
/// </summary>
internal static class SharedAssets
{
    /// <summary>
    /// Every asset <paramref name="userId"/> sees, untracked, their own first.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="justMe">Their Just me view, which leaves out those shared with them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<List<VisibleItem<Asset>>> ForAsync(FinanceTrackerContext context, Guid userId,
        bool justMe, CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.Assets, userId, ShareItemType.Asset, justMe, cancellationToken);

    /// <summary>
    /// Makes sure the user and the owner of what's linked to it, e.g. a mortgage or a bill, both see asset
    /// <paramref name="assetId"/>, their own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="ownerId">The owner of what's linked, the same as <paramref name="userId"/> for their own.</param>
    /// <param name="assetId">The asset.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">Either doesn't see it.</exception>
    public static async Task EnsureBothSeeAsync(FinanceTrackerContext context, Guid userId, Guid ownerId,
        Guid assetId, CancellationToken cancellationToken)
    {
        foreach (Guid who in new HashSet<Guid> { userId, ownerId })
        {
            List<VisibleItem<Asset>> seen = await ForAsync(context, who, justMe: false, cancellationToken);

            if (!seen.Exists(x => x.Item.Id == assetId))
            {
                throw new NotFoundException($"No asset {assetId} the user and its link's owner both see was found.");
            }
        }
    }

    /// <summary>
    /// Every asset <paramref name="userId"/> sees, each with what its linked transactions moved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="justMe">Their Just me view, which leaves out those shared with them.</param>
    /// <param name="timeZone">Where the user is, for the day each moved money.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<ValuedAsset>> ValuedForAsync(FinanceTrackerContext context, Guid userId,
        bool justMe, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<VisibleItem<Asset>> assets = await ForAsync(context, userId, justMe, cancellationToken);

        return await ValuedAsync(context, assets, timeZone, cancellationToken);
    }

    /// <summary>
    /// Each of <paramref name="assets"/> with what its linked transactions and the payday lines tied to it moved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets.</param>
    /// <param name="timeZone">Where the user is, for the day each moved money.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<ValuedAsset>> ValuedAsync(FinanceTrackerContext context,
        IReadOnlyList<VisibleItem<Asset>> assets, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<Guid> ids = assets.Select(static x => x.Item.Id).ToList();
        List<BankTransaction> linked = await PaymentsAsync(context, ids, cancellationToken);
        ILookup<Guid, BankTransaction> payments = linked.ToLookup(static x => x.AssetPayment!.AssetId!.Value);
        HashSet<Guid> linkedIds = [.. linked.Select(static x => x.Id)];
        List<PaydayAllocationMonth> paydays = await PaydaysAsync(context, assets, cancellationToken);

        List<ValuedAsset> valued = [];

        foreach (VisibleItem<Asset> asset in assets)
        {
            List<PaydayPayment> fromPayday = [.. paydays.SelectMany(month => month.LinesInto(asset.Item.Id, linkedIds)
                .Select(line => new PaydayPayment(month.UserId, line)))];

            List<AssetMovement> movements =
            [
                .. payments[asset.Item.Id].Select(x => AssetMovement.Of(x, timeZone)),
                .. fromPayday.Select(static x => new AssetMovement(x.Line.DoneOn!.Value, x.Line.Given))
            ];

            valued.Add(new ValuedAsset(asset, movements, fromPayday));
        }

        return valued;
    }

    /// <summary>
    /// Everyone who sees one of <paramref name="assets"/>, their owners and the people they're shared with, so
    /// anyone whose payday allocation may pay into one.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<HashSet<Guid>> PeopleSeeingAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Asset> assets, CancellationToken cancellationToken)
    {
        HashSet<Guid> people = [.. assets.Select(static x => x.UserId)];

        if (assets.Count == 0)
        {
            return people;
        }

        List<Guid> ids = [.. assets.Select(static x => x.Id)];

        var shared = await (
                from share in context.Shares
                join link in context.UserLinks on share.LinkId equals link.Id
                where share.ItemType == ShareItemType.Asset && ids.Contains(share.ItemId)
                select new { SharedBy = share.UserId, link.FirstOfPair, link.SecondOfPair })
            .ToListAsync(cancellationToken);

        foreach (var share in shared)
        {
            people.Add(share.SharedBy == share.FirstOfPair ? share.SecondOfPair : share.FirstOfPair);
        }

        return people;
    }

    /// <summary>
    /// The payday records of everyone who sees one of <paramref name="assets"/>, untracked. Lines are inside each
    /// record's encrypted JSON, so every record of theirs is read.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static Task<List<PaydayAllocationMonth>> PaydaysAsync(FinanceTrackerContext context,
        IReadOnlyList<VisibleItem<Asset>> assets, CancellationToken cancellationToken) =>
        PaydaysAsync(context, [.. assets.Select(static x => x.Item)], cancellationToken);

    /// <summary>
    /// The payday records of everyone who sees one of <paramref name="assets"/>, untracked. Lines are inside each
    /// record's encrypted JSON, so every record of theirs is read.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<PaydayAllocationMonth>> PaydaysAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Asset> assets, CancellationToken cancellationToken)
    {
        if (assets.Count == 0)
        {
            return [];
        }

        List<Guid> people = [.. await PeopleSeeingAsync(context, assets, cancellationToken)];

        return await context.PaydayAllocationMonths.AsNoTracking()
            .Where(x => people.Contains(x.UserId))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Every transaction that moved money into or out of one of <paramref name="assetIds"/>, untracked, whoever's
    /// account it's on. Costs of owning them are left out, as they don't change their value. Each moved money once, so
    /// a joint account's hidden copy is left out unless it fills a gap.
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

        List<BankTransaction> linked = await context.BankTransactions.AsNoTracking()
            .Where(x => x.AssetPayment != null && x.AssetPayment.AssetId != null &&
                        assetIds.Contains(x.AssetPayment.AssetId.Value))
            .Where(x => x.FillsJointGap || !hiddenCopies.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        // The kind is encrypted, so the costs are left out once read
        return linked.Where(static x => x.AssetPayment!.Kind == AssetLinkKind.Value).ToList();
    }
}
