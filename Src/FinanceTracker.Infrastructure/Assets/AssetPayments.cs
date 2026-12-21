using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// Saying which asset a transaction paid money into or took it out of, or is a cost of, one at a time or in bulk.
/// </summary>
internal static class AssetPayments
{
    /// <summary>
    /// Says <paramref name="transaction"/> is for <paramref name="asset"/>, or no asset. A user's own asset is shared
    /// with the transaction's owner, so they see what it's called.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who says so.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="asset">The asset as the user sees it, null for none.</param>
    /// <param name="now">When.</param>
    /// <param name="kind">Whether it changes the asset's value or is a cost of owning it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task PayAsync(FinanceTrackerContext context, Guid userId, BankTransaction transaction,
        VisibleItem<DomainAsset>? asset, DateTime now, AssetLinkKind kind, CancellationToken cancellationToken)
    {
        if (asset is null)
        {
            transaction.PayIntoNoAsset(now);
        }
        else
        {
            transaction.PayIntoAsset(asset.Item, userId, now, sharedWithThem: !asset.IsOwn, kind);

            if (asset.IsOwn)
            {
                await AnnotationShares.ShareWithOwnerAsync(context, userId, transaction, ShareItemType.Asset,
                    asset.Item.Id, now, cancellationToken);
            }
        }

        context.RecordSharedChange(userId, transaction, SharedThing.Transaction, SharedChange.Changed);
    }
}
