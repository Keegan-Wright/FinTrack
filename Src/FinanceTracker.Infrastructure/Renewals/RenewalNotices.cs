using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Renewals;

/// <summary>
/// After each sync, reminds the current user of a renewal once it's within as many days of its date as was chosen
/// for it, e.g. a passport months ahead. Their own and those shared with them. Said once for each date, so renewing
/// it starts the wait again. Who it's with and its reference are never in the notice, as notices can go by email.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class RenewalNotices : ServiceBase<RenewalNotices>, ISyncNotices
{
    /// <summary>
    /// Where renewals are seen and renewed.
    /// </summary>
    public const string RenewalsLink = "Renewals";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public RenewalNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<RenewalNotices> logger,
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
        List<VisibleItem<Renewal>> renewals;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            renewals = await SharedRenewals.ForAsync(context, UserId, justMe: false, cancellationToken);
        }

        foreach (VisibleItem<Renewal> visible in renewals.Where(x => x.Item.IsReminderDue(today)))
        {
            Renewal renewal = visible.Item;
            string title = Title(NoticeText.Named(renewal.Name, visible.SharedBy), renewal.RenewsOn, today);

            await _notifier.NotifyAsync(NotificationKind.RenewalDue,
                $"renewal:{renewal.Id:N}:{renewal.RenewsOn:yyyyMMdd}", title,
                "Once it's renewed, press Renewed so FinTrack moves it on to its next date.", RenewalsLink,
                cancellationToken);
        }
    }

    /// <summary>
    /// e.g. <c>Car insurance is due for renewal in 30 days</c>, or <c>was due on 3 March</c> once it's passed.
    /// </summary>
    /// <param name="name">Its name, saying who shared it.</param>
    /// <param name="renewsOn">The date it's due.</param>
    /// <param name="today">Today where the user is.</param>
    private static string Title(string name, DateOnly renewsOn, DateOnly today)
    {
        if (renewsOn < today)
        {
            return $"{name} was due for renewal on {NoticeText.Day(renewsOn)}";
        }

        return $"{name} is due for renewal {NoticeText.DueIn(renewsOn, today)}";
    }
}
