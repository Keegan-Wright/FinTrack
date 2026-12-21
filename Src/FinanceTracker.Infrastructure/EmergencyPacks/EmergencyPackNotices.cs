using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// After each sync, reminds the current user to make their "if something happens to me" pack again once it's
/// <see cref="EmergencyPack.RemindAfterMonths"/> months since they last did. Only once they've made one, and once for
/// each time it's due. The notice never says what's in the pack, as notices can go by email.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class EmergencyPackNotices : ServiceBase<EmergencyPackNotices>, ISyncNotices
{
    /// <summary>
    /// Where the pack is made.
    /// </summary>
    public const string YourDataLink = "YourData";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public EmergencyPackNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<EmergencyPackNotices> logger,
        TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        EmergencyPack? pack;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            pack = await context.EmergencyPacks.AsNoTracking().OwnedBy(UserId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        if (pack?.RemindOn is not { } remindOn || !pack.IsReminderDue(_timeProvider.Today))
        {
            return;
        }

        await _notifier.NotifyAsync(NotificationKind.EmergencyPackDue, $"emergency-pack:{remindOn:yyyyMMdd}",
            "It's 6 months since you made your emergency pack",
            "Make a new one on Your data, so whoever reads it has what's changed since.", YourDataLink,
            cancellationToken);
    }
}
