using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// After each sync, reminds the current user to update an asset's value once it's gone as many months without one as
/// its owner asked, e.g. their pension every 3 months. Their own, and those shared with them that they can change. Said
/// once for each value, so a new value starts the wait again.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class AssetNotices : ServiceBase<AssetNotices>, ISyncNotices
{
    /// <summary>
    /// Where assets are updated.
    /// </summary>
    public const string AssetsLink = "Assets";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public AssetNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<AssetNotices> logger,
        TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        List<VisibleItem<Asset>> assets;
        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            assets = await SharedAssets.ForAsync(context, UserId, justMine: false, cancellationToken);
        }

        foreach (VisibleItem<Asset> visible in assets.Where(x => x.CanChange && x.Item.IsUpdateDue(today)))
        {
            // The title says no amount, the message does
            Asset asset = visible.Item;
            string title = $"{NoticeText.Named(asset.Name, visible.SharedBy)} is due a new value";
            await _notifier.NotifyWithAmountsAsync(NotificationKind.AssetValueDue,
                $"asset-value:{asset.Id:N}:{asset.Latest.On:yyyyMMdd}", title, title,
                $"It was last valued at {NoticeText.Money(asset.Latest.Value)} on " +
                $"{NoticeText.Day(asset.Latest.On)}. Update it so your net worth stays right.", AssetsLink,
                cancellationToken);
        }
    }
}
