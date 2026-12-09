using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;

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
    public static Task<List<VisibleItem<DomainAsset>>> ForAsync(FinanceTrackerContext context, Guid userId,
        bool justMine, CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.Assets, userId, ShareItemType.Asset, justMine, cancellationToken);
}
