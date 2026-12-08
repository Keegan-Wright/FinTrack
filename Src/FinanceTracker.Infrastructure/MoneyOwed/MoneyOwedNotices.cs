using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.MoneyOwed;

/// <summary>
/// After each sync, ticks off the money the current user expects back that has come in and tells them it did, then
/// tells them about any still to come after the day it was due back. Each is said once.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class MoneyOwedNotices : ServiceBase<MoneyOwedNotices>, ISyncNotices
{
    /// <summary>
    /// Where the notifications link to.
    /// </summary>
    public const string OwedLink = "Owed";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public MoneyOwedNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<MoneyOwedNotices> logger,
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
        IReadOnlyList<MoneyBack> cameBack;
        List<ExpectedMoney> late;
        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            cameBack = await MoneyBackWatch.TickOffWhatCameAsync(context, UserId, _timeProvider.LocalTimeZone,
                cancellationToken);

            late = await context.ExpectedMoney.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        }

        foreach (MoneyBack back in cameBack)
        {
            ExpectedMoney expected = back.Expected;
            string from = FromText(expected);
            DateOnly cameOn = back.MoneyIn.OccurredAt.LocalDayIn(_timeProvider.LocalTimeZone);

            await _notifier.NotifyWithAmountsAsync(NotificationKind.MoneyCameBack,
                $"money-back:{expected.Id:N}",
                $"{NoticeText.Money(expected.Amount)}{from} came back",
                $"Money{from} came back",
                $"For {expected.Description} on {NoticeText.Day(expected.PaidOn)}. It came in as " +
                $"{back.MoneyIn.Description} on {NoticeText.Day(cameOn)}.", OwedLink, cancellationToken);
        }

        foreach (ExpectedMoney expected in late.Where(x => x.IsLate(today)))
        {
            string from = FromText(expected);

            await _notifier.NotifyWithAmountsAsync(NotificationKind.MoneyBackLate,
                $"money-back-late:{expected.Id:N}",
                $"{NoticeText.Money(expected.Amount)}{from} not back yet",
                $"Money{from} not back yet",
                $"For {expected.Description} on {NoticeText.Day(expected.PaidOn)}, due back by " +
                $"{NoticeText.Day(expected.DueOn)}. If it came another way, tick it off.", OwedLink,
                cancellationToken);
        }
    }

    /// <summary>
    /// Who it's from as the notifications say it, e.g. <c> from Sam</c>, empty when not said.
    /// </summary>
    /// <param name="expected">The money expected back.</param>
    private static string FromText(ExpectedMoney expected)
    {
        if (expected.From is null)
        {
            return string.Empty;
        }

        return $" from {expected.From}";
    }
}
