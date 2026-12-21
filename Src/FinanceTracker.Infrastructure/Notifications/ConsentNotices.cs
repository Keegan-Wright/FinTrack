using System.Globalization;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Notifications;

/// <inheritdoc cref="IConsentNotices"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IConsentNotices>]
public sealed class ConsentNotices : ServiceBase<ConsentNotices>, IConsentNotices
{
    /// <summary>
    /// Where a connection is renewed.
    /// </summary>
    public const string RenewLink = "ProviderSetup";

    /// <summary>
    /// How long before consent ends the first warning comes.
    /// </summary>
    public static readonly TimeSpan WeekOut = TimeSpan.FromDays(7);

    /// <summary>
    /// How long before consent ends the last warning comes.
    /// </summary>
    public static readonly TimeSpan DayOut = TimeSpan.FromDays(1);

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="notifier">Raises notifications.</param>
    public ConsentNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ConsentNotices> logger,
        TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        DateTime now = _timeProvider.UtcNow;
        DateTime warnFrom = now + WeekOut;
        DateTime endedSince = EndedSince(now);

        List<(Guid Id, string Name, DateTime EndsAt)> connections;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            // A connection stops syncing when the last of its consents ends. One the user paused isn't asked about,
            // checked once loaded as it's encrypted
            connections = (await context.BankConnections.OwnedBy(UserId)
                    .Select(static x => new
                    {
                        x.Id, x.Name, x.SyncPaused, ConsentExpiresAt = x.Authorisations.Max(a => a.ConsentExpiresAt)
                    })
                    .Where(x => x.ConsentExpiresAt <= warnFrom && x.ConsentExpiresAt > endedSince)
                    .ToListAsync(cancellationToken))
                .Where(static x => !x.SyncPaused)
                .Select(static x => (x.Id, x.Name, x.ConsentExpiresAt))
                .ToList();
        }

        foreach ((Guid id, string name, DateTime endsAt) in connections)
        {
            await NotifyForAsync(id, name, endsAt, now, cancellationToken);
        }
    }

    /// <summary>
    /// The earliest a consent can have ended and still be told about. One that ended longer ago than read
    /// notifications are kept is passed over, so pruning its notice doesn't raise it again, see
    /// <see cref="NotificationRetention"/>.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public static DateTime EndedSince(DateTime now) => now - NotificationRetention.ReadKeptFor;

    /// <summary>
    /// Says a connection's consent has ended, or ends within a day or soon.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="name">The bank's name.</param>
    /// <param name="endsAt">When consent ends.</param>
    /// <param name="now">The time now, in UTC.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<bool> NotifyForAsync(Guid connectionId, string name, DateTime endsAt, DateTime now,
        CancellationToken cancellationToken)
    {
        // Keyed by the connection and the day this consent ends, so renewing, which moves it, warns afresh
        string consent = $"{connectionId:N}:{endsAt:yyyyMMdd}";

        if (now >= endsAt)
        {
            return _notifier.NotifyAsync(NotificationKind.ConsentEnded, $"consent-ended:{consent}",
                $"{name} access has ended",
                $"FinTrack can no longer sync {name}. Renew access to start syncing it again.",
                RenewLink, cancellationToken);
        }

        string endDate = LocalDate(endsAt);

        if (endsAt - now <= DayOut)
        {
            return _notifier.NotifyAsync(NotificationKind.ConsentEndingSoon, $"consent-ending-day:{consent}",
                $"{name} access ends within a day",
                $"Renew access before {endDate} to keep {name} syncing.", RenewLink, cancellationToken);
        }

        int days = (int)Math.Ceiling((endsAt - now).TotalDays);

        return _notifier.NotifyAsync(NotificationKind.ConsentEndingSoon, $"consent-ending-week:{consent}",
            $"{name} access ends in {days} days",
            $"Renew access before {endDate} to keep {name} syncing.", RenewLink, cancellationToken);
    }

    // The day as the app's users see it, in the app's time zone and culture
    /// <summary>
    /// The day, where the user is, e.g. <c>14 November</c>.
    /// </summary>
    /// <param name="utc">The time, in UTC.</param>
    private string LocalDate(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeProvider.LocalTimeZone)
            .ToString("d MMMM", CultureInfo.CurrentCulture);
}
