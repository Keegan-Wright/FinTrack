using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// After each sync, reminds the current user to update an asset's value once it's gone as many months without one as
/// they asked, e.g. their pension every 3 months. Said once for each value, so a new value starts the wait again.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class AssetNotices : ServiceBase<AssetNotices>, ISyncNotices
{
    /// <summary>
    /// Where assets are updated.
    /// </summary>
    public const string NetWorthLink = "NetWorth";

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
        List<Asset> assets;
        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            assets = await context.Assets.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        }

        foreach (Asset asset in assets.Where(x => x.IsUpdateDue(today)))
        {
            // The title says no amount, the message does
            string title = $"Time to update {asset.Name}'s value";
            await _notifier.NotifyWithAmountsAsync(NotificationKind.AssetValueDue,
                $"asset-value:{asset.Id:N}:{asset.Latest.On:yyyyMMdd}", title, title,
                $"It was last valued at {NoticeText.Money(asset.Latest.Value)} on " +
                $"{NoticeText.Day(asset.Latest.On)}. Update it on the Net worth page so your net worth stays right.",
                NetWorthLink, cancellationToken);
        }
    }
}
