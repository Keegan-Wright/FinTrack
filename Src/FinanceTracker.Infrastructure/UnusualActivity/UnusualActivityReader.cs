using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.UnusualActivity;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Common.UnusualActivity;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.UnusualActivity;

/// <inheritdoc cref="IUnusualActivityReader"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IUnusualActivityReader>]
public sealed class UnusualActivityReader : ServiceBase<UnusualActivityReader>, IUnusualActivityReader
{
    private readonly IAccountScope _accountScope;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    public UnusualActivityReader(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<UnusualActivityReader> logger,
        IAccountScope accountScope, TimeProvider timeProvider)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<List<UnusualPayment>> GetUnusualAsync(DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateTime start = ReviewPeriods.StartOfDayUtc(from, timeZone);
        DateTime end = ReviewPeriods.StartOfDayUtc(to.AddDays(1), timeZone);

        // The days before the first too, so a payment on it can be seen as a duplicate of one just before
        DateTime readFrom = start.AddDays(-UnusualActivityChecker.DuplicateDays);

        List<BankTransaction> read;
        List<Bill> endedBills;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

            // Dates are encrypted, so the day index narrows them and the decrypted dates give the exact range
            read = await context.BankTransactions.InView(view)
                .WhereEncryptedDayWithin(static x => x.OccurredAt, readFrom.AddDays(-1), end.AddDays(1), context)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            endedBills = (await context.Bills.OwnedBy(UserId).AsNoTracking()
                    .ToListAsync(cancellationToken))
                .Where(static x => x.EndedByUser)
                .ToList();
        }

        List<BankTransaction> recent = read.Where(x => x.OccurredAt >= readFrom && x.OccurredAt < end).ToList();
        List<BankTransaction> inRange = recent.Where(x => x.OccurredAt >= start).ToList();

        List<UnusualPayment> unusual = [];

        foreach (DuplicatePayment duplicate in UnusualActivityChecker.Duplicates(recent, x => x.OccurredAt >= start))
        {
            unusual.Add(Found(UnusualPaymentKind.PossibleDuplicate, duplicate.Second, timeZone) with
            {
                AlsoPaidOn = duplicate.First.OccurredAt.LocalDayIn(timeZone)
            });
        }

        foreach (BankTransaction charge in inRange.Where(UnusualActivityChecker.IsBankCharge))
        {
            unusual.Add(Found(UnusualPaymentKind.BankCharge, charge, timeZone));
        }

        foreach (BankTransaction payment in inRange)
        {
            if (UnusualActivityChecker.EndedBillCharged(endedBills, payment, timeZone) is not { } bill)
            {
                continue;
            }

            unusual.Add(Found(UnusualPaymentKind.EndedBillCharged, payment, timeZone) with
            {
                BillName = bill.Name,
                BillEndedOn = bill.EndedOn
            });
        }

        return unusual.OrderByDescending(static x => x.PaidOn).ToList();
    }

    /// <summary>
    /// <paramref name="payment"/> as one worth a second look.
    /// </summary>
    /// <param name="kind">Why it's worth a look.</param>
    /// <param name="payment">The payment.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static UnusualPayment Found(UnusualPaymentKind kind, BankTransaction payment, TimeZoneInfo timeZone) =>
        new()
        {
            Kind = kind,
            AccountId = payment.AccountId,
            Description = payment.Description,
            Amount = -payment.Amount,
            PaidOn = payment.OccurredAt.LocalDayIn(timeZone)
        };
}
