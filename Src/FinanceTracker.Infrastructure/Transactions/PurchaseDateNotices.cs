using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// After each sync, reminds the current user of the last day to return something they bought, within
/// <see cref="ChangePurchaseDates.ReturnByReminderDays"/>, and of a warranty ending, within
/// <see cref="ChangePurchaseDates.WarrantyReminderDays"/>. On the transactions they
/// see, their own and those shared with them. Each said once for its date.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class PurchaseDateNotices : ServiceBase<PurchaseDateNotices>, ISyncNotices
{
    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public PurchaseDateNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<PurchaseDateNotices> logger,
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
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        List<BankTransaction> purchases;
        AccountsInView all;
        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            // The dates are encrypted, but a purchase without one has nulls, so only those with dates are read
            all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);
            purchases = await context.BankTransactions.InView(all)
                .Where(static x => x.ReturnBy != null || x.WarrantyUntil != null)
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }

        foreach (BankTransaction purchase in purchases)
        {
            string description = all.DescriptionOf(purchase);
            DateOnly boughtOn = purchase.OccurredAt.LocalDayIn(timeZone);
            string link = Link(description, boughtOn);

            if (purchase.ReturnBy is { } returnBy &&
                IsWithin(returnBy, today, ChangePurchaseDates.ReturnByReminderDays))
            {
                await _notifier.NotifyWithAmountsAsync(NotificationKind.ReturnWindowCloses,
                    $"return-by:{purchase.Id:N}:{returnBy:yyyyMMdd}",
                    $"Last day to return {NoticeText.Money(-purchase.Amount, purchase.Currency)} at {description} is " +
                    NoticeText.DueIn(returnBy, today),
                    $"Last day to return what you bought at {description} is {NoticeText.DueIn(returnBy, today)}",
                    $"Bought on {NoticeText.Day(boughtOn)}, to return by {NoticeText.Day(returnBy)}. If you're " +
                    "keeping it, mark this read.", link, cancellationToken);
            }

            if (purchase.WarrantyUntil is { } warrantyUntil &&
                IsWithin(warrantyUntil, today, ChangePurchaseDates.WarrantyReminderDays))
            {
                await _notifier.NotifyWithAmountsAsync(NotificationKind.WarrantyEnds,
                    $"warranty-ends:{purchase.Id:N}:{warrantyUntil:yyyyMMdd}",
                    $"Warranty on {NoticeText.Money(-purchase.Amount, purchase.Currency)} at {description} ends on " +
                    NoticeText.Day(warrantyUntil),
                    $"Warranty on what you bought at {description} ends on {NoticeText.Day(warrantyUntil)}",
                    $"Bought on {NoticeText.Day(boughtOn)}. Check it still works while it's covered.", link,
                    cancellationToken);
            }
        }
    }

    /// <summary>
    /// The transactions page on the day it was bought, searching for it.
    /// </summary>
    /// <param name="description">Its description as the user sees it.</param>
    /// <param name="boughtOn">The day it was bought where the user is.</param>
    private static string Link(string description, DateOnly boughtOn)
    {
        TransactionFilterLink link = new() { From = boughtOn, To = boughtOn, Text = description };
        return $"{TransactionNotices.TransactionsLink}{link.Write()}";
    }

    /// <summary>
    /// Whether <paramref name="day"/> is from today to <paramref name="days"/> ahead.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="days">How many days ahead.</param>
    private static bool IsWithin(DateOnly day, DateOnly today, int days) =>
        day >= today && day.DayNumber - today.DayNumber <= days;
}
