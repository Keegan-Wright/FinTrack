using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.UnusualActivity;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user about payments worth a second look, from their own accounts and those shared with them. A
/// payment that may have been charged twice, a bank charge, and a bill they ended charging again, see
/// <see cref="UnusualActivityChecker"/>. Each is said once, and marking it read is the user saying it's fine.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class UnusualActivityNotices : ServiceBase<UnusualActivityNotices>, ISyncNotices
{
    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public UnusualActivityNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<UnusualActivityNotices> logger, TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        DateTime newFrom = _timeProvider.UtcNow.AddDays(-TransactionNotices.LookBackDays);
        List<BankTransaction> recent;
        List<Bill> endedBills;
        Dictionary<Guid, string> accountNames;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

            recent = await LoadRecentAsync(context, all, newFrom.AddDays(-UnusualActivityChecker.DuplicateDays),
                cancellationToken);

            endedBills = (await context.Bills.OwnedBy(UserId).AsNoTracking()
                    .ToListAsync(cancellationToken))
                .Where(static x => x.EndedByUser)
                .ToList();

            accountNames = await all.LabelsAsync(context, cancellationToken);
        }

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        List<BankTransaction> fresh = recent.Where(x => x.OccurredAt >= newFrom).ToList();

        foreach (DuplicatePayment duplicate in UnusualActivityChecker.Duplicates(recent, x => x.OccurredAt >= newFrom))
        {
            await NotifyDuplicateAsync(duplicate, accountNames, timeZone, cancellationToken);
        }

        foreach (BankTransaction charge in fresh.Where(UnusualActivityChecker.IsBankCharge))
        {
            await _notifier.NotifyWithAmountsAsync(NotificationKind.BankCharge, $"bank-charge:{charge.Id:N}",
                $"{NoticeText.Money(-charge.Amount, charge.Currency)} charged by your bank", "Your bank charged you",
                $"{charge.Description}{From(charge, accountNames)} on " +
                $"{NoticeText.Day(charge.OccurredAt.LocalDayIn(timeZone))}.", Link(charge, timeZone),
                cancellationToken);
        }

        foreach (BankTransaction payment in fresh)
        {
            if (UnusualActivityChecker.EndedBillCharged(endedBills, payment, timeZone) is not { } bill)
            {
                continue;
            }

            await _notifier.NotifyWithAmountsAsync(NotificationKind.EndedBillCharged,
                $"ended-bill-charged:{payment.Id:N}",
                $"{bill.Name} charged {NoticeText.Money(-payment.Amount, payment.Currency)} after you ended it",
                $"{bill.Name} charged after you ended it",
                $"Paid{From(payment, accountNames)} on {NoticeText.Day(payment.OccurredAt.LocalDayIn(timeZone))}, " +
                $"after it ended on {NoticeText.Day(bill.EndedOn!.Value)}. Check it's cancelled.",
                Link(payment, timeZone), cancellationToken);
        }
    }

    /// <summary>
    /// Says a payment may have been charged twice.
    /// </summary>
    private async Task NotifyDuplicateAsync(DuplicatePayment duplicate, Dictionary<Guid, string> accountNames,
        TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        BankTransaction first = duplicate.First;
        BankTransaction second = duplicate.Second;
        DateOnly firstDay = first.OccurredAt.LocalDayIn(timeZone);
        DateOnly secondDay = second.OccurredAt.LocalDayIn(timeZone);

        string when = $"on {NoticeText.Day(firstDay)} and {NoticeText.Day(secondDay)}";

        if (firstDay == secondDay)
        {
            when = $"twice on {NoticeText.Day(firstDay)}";
        }

        TransactionFilterLink link = new() { From = firstDay, To = secondDay, Text = second.Description };

        await _notifier.NotifyWithAmountsAsync(NotificationKind.PossibleDuplicate,
            $"possible-duplicate:{first.Id:N}:{second.Id:N}",
            $"{NoticeText.Money(-second.Amount, second.Currency)} to {second.Description} may have been charged twice",
            $"A payment to {second.Description} may have been charged twice",
            $"Paid{From(second, accountNames)} {when}. If it's right, mark this read.",
            $"{TransactionNotices.TransactionsLink}{link.Write()}", cancellationToken);
    }

    /// <summary>
    /// Booked and pending transactions from <paramref name="from"/> on. Dates are encrypted, so the day index narrows
    /// them and the decrypted dates give the exact range.
    /// </summary>
    private static async Task<List<BankTransaction>> LoadRecentAsync(FinanceTrackerContext context,
        AccountsInView all, DateTime from, CancellationToken cancellationToken)
    {
        List<BankTransaction> recent = await context.BankTransactions.InView(all)
            .WhereEncryptedDayWithin(x => x.OccurredAt, from.AddDays(-1), null, context)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return recent.Where(x => x.OccurredAt >= from).ToList();
    }

    /// <summary>
    /// e.g. <c> from Current</c>, empty when the account's name isn't known.
    /// </summary>
    private static string From(BankTransaction transaction, Dictionary<Guid, string> accountNames)
    {
        if (accountNames.TryGetValue(transaction.AccountId, out string? name))
        {
            return $" from {name}";
        }

        return string.Empty;
    }

    /// <summary>
    /// The transactions page on the payment's day, searching for it.
    /// </summary>
    private static string Link(BankTransaction transaction, TimeZoneInfo timeZone)
    {
        DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);
        TransactionFilterLink link = new() { From = day, To = day, Text = transaction.Description };

        return $"{TransactionNotices.TransactionsLink}{link.Write()}";
    }
}
