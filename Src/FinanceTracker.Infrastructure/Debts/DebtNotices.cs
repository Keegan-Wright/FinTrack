using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Debts;

/// <summary>
/// After each sync, tells the current user a mortgage's deal ends within <see cref="DealEndsDays"/>, so they can look
/// at new deals before it moves onto the lender's standard rate. Their own, and those shared with them. Said once for
/// each deal end.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class DebtNotices : ServiceBase<DebtNotices>, ISyncNotices
{
    /// <summary>
    /// How many days before a deal ends to say so, about 3 months. Lenders usually let a new deal be chosen 3 to 6
    /// months ahead.
    /// </summary>
    public const int DealEndsDays = 90;

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public DebtNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<DebtNotices> logger,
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
        List<VisibleItem<Debt>> debts;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);
            debts = await SharedDebts.ForAsync(context, UserId, all, cancellationToken);
        }

        foreach (VisibleItem<Debt> visible in debts)
        {
            Debt debt = visible.Item;

            if (!debt.IsMortgage || debt.DealEndsOn is not { } dealEnds || !IsWithin(dealEnds, today))
            {
                continue;
            }

            // The title says no amount, nor does the message
            string name = NoticeText.Named(debt.Name, visible.SharedBy);
            string title = $"{name}'s deal ends on {NoticeText.Day(dealEnds)}";

            await _notifier.NotifyWithAmountsAsync(NotificationKind.MortgageDealEnds,
                $"mortgage-deal:{debt.Id:N}:{dealEnds:yyyyMMdd}", title, title,
                "Look at new deals now, before it moves onto your lender's standard rate.", $"Debts/{debt.Id}",
                cancellationToken);
        }
    }

    /// <summary>
    /// Whether <paramref name="day"/> is from today to <see cref="DealEndsDays"/> ahead.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="today">Today where the user is.</param>
    private static bool IsWithin(DateOnly day, DateOnly today) =>
        day >= today && day.DayNumber - today.DayNumber <= DealEndsDays;
}
