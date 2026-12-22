using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Bills;

/// <inheritdoc cref="IBillSyncService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBillSyncService>]
public class BillSyncService : ServiceBase<BillSyncService>, IBillSyncService
{
    /// <summary>
    /// How far back each sync matches, over the transactions already stored. Long enough to see a quarterly bill's
    /// last payment, so its price is followed. The longest quarter (92 days), the matching window either side of a
    /// due date, see <see cref="BillMatcher.WindowDays"/>, and a few days for a missed sync. Yearly bills are matched
    /// over their whole history once, when they're added. Also enough for three monthly payments in a row, see
    /// <see cref="SubscriptionDetector"/>.
    /// </summary>
    public const int RecentDays = 100;

    private readonly TimeProvider _timeProvider;
    private readonly FinTrackMetrics _metrics;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="metrics">Records its metrics.</param>
    public BillSyncService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BillSyncService> logger,
        TimeProvider timeProvider, FinTrackMetrics metrics) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _metrics = metrics;
    }

    /// <inheritdoc/>
    public async Task<BillSyncSummary> SyncAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<BankAccount> accounts = await context.BankAccounts.OwnedBy(UserId)
            .Include(static x => x.StandingOrders)
            .Include(static x => x.DirectDebits)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Bill> bills = await context.Bills.OwnedBy(UserId).ToListAsync(cancellationToken);

        BillSeedSummary seeded = BillSeeder.Seed(accounts, bills, today);
        context.Bills.AddRange(seeded.Added);
        bills.AddRange(seeded.Added);

        DateOnly from = MatchFrom(seeded.Added, today);
        List<BankTransaction> transactions = await LoadTransactionsAsync(context, UserId, from, cancellationToken);

        int matched = BillMatcher.Match(bills, transactions, timeZone, _timeProvider.UtcNow);
        await RebuildPriceHistoriesAsync(context, bills, transactions, timeZone, today, cancellationToken);
        await ForgetPriceChangesNotPaidAsync(context, bills, transactions, timeZone, today, cancellationToken);
        int pricesChanged = FollowPrices(bills, transactions, from, timeZone, today);

        // After matching, so payments that now pay a bill aren't suggested as one
        List<BillSuggestion> suggestions = await context.BillSuggestions.OwnedBy(UserId).ToListAsync(cancellationToken);

        IReadOnlyList<DetectedSubscription> detected =
            SubscriptionDetector.Detect(bills, transactions, timeZone, today);

        SuggestionChanges suggested = SubscriptionDetector.Suggest(UserId, suggestions, detected);
        context.BillSuggestions.AddRange(suggested.Added);
        context.BillSuggestions.RemoveRange(suggested.Removed);

        await context.SaveChangesAsync(cancellationToken);

        BillSyncSummary summary = new(seeded.Added.Count, seeded.Ended, matched, pricesChanged,
            suggested.Added.Count);

        Logger.LogSyncedBills(UserId, summary.Added, summary.Ended, summary.Matched, summary.PricesChanged,
            summary.Suggested);

        CurrentActivity.Tag(
            (TelemetryTags.BillsAdded, summary.Added),
            (TelemetryTags.BillsEnded, summary.Ended),
            (TelemetryTags.BillsMatched, summary.Matched),
            (TelemetryTags.BillsPricesChanged, summary.PricesChanged),
            (TelemetryTags.SubscriptionsSuggested, summary.Suggested));

        _metrics.BillsSynced(summary.Added, summary.Ended, summary.PricesChanged, summary.Matched, summary.Suggested);

        return summary;
    }

    /// <inheritdoc/>
    public Task<int> MatchFromAsync(DateOnly from, CancellationToken cancellationToken) =>
        MatchFromForAsync(UserId, from, cancellationToken);

    /// <inheritdoc/>
    public async Task<int> MatchFromForAsync(Guid ownerId, DateOnly from, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<Bill> bills = await context.Bills.OwnedBy(ownerId).ToListAsync(cancellationToken);
        List<BankTransaction> transactions = await LoadTransactionsAsync(context, ownerId, from, cancellationToken);

        int matched = BillMatcher.Match(bills, transactions, _timeProvider.LocalTimeZone, _timeProvider.UtcNow);

        await RebuildPriceHistoriesAsync(context, bills, transactions, _timeProvider.LocalTimeZone,
            _timeProvider.Today, cancellationToken);

        await ForgetPriceChangesNotPaidAsync(context, bills, transactions, _timeProvider.LocalTimeZone,
            _timeProvider.Today, cancellationToken);

        FollowPrices(bills, transactions, from, _timeProvider.LocalTimeZone, _timeProvider.Today);

        await context.SaveChangesAsync(cancellationToken);

        return matched;
    }

    /// <summary>
    /// The recent days, or back to the start of a bill new this run so its history is matched once.
    /// </summary>
    /// <param name="added">The bills added this run.</param>
    /// <param name="today">Today where the user is.</param>
    private static DateOnly MatchFrom(IReadOnlyList<Bill> added, DateOnly today)
    {
        DateOnly from = today.AddDays(-RecentDays);

        foreach (Bill bill in added)
        {
            DateOnly start = bill.StartsOn.AddDays(-BillMatcher.WindowDays);

            if (start < from)
            {
                from = start;
            }
        }

        return from;
    }

    /// <summary>
    /// Tracked, so saving writes only the transactions the matcher changed. Dates are encrypted, so the day index
    /// narrows them and the decrypted dates give the exact range.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">The owner.</param>
    /// <param name="from">The first day to match.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<BankTransaction>> LoadTransactionsAsync(FinanceTrackerContext context,
        Guid ownerId, DateOnly from, CancellationToken cancellationToken)
    {
        DateTime fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(ownerId)
            .WhereEncryptedDayWithin(x => x.OccurredAt, fromUtc, null, context)
            .ToListAsync(cancellationToken);

        return transactions.Where(x => x.OccurredAt >= fromUtc).ToList();
    }

    /// <summary>
    /// Works out the price changes of each bill not yet gone through from all its payments, once, see
    /// <see cref="BillPriceHistory"/>. Existing bills are gone through on their first sync after price changes were
    /// kept, new ones when they're added.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="bills">The user's bills.</param>
    /// <param name="transactions">The transactions loaded this run, whose matching is newer than what's stored.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task RebuildPriceHistoriesAsync(FinanceTrackerContext context, List<Bill> bills,
        List<BankTransaction> transactions, TimeZoneInfo timeZone, DateOnly today,
        CancellationToken cancellationToken)
    {
        List<Bill> waiting = bills.Where(static x => !x.PriceHistoryRebuilt).ToList();

        if (waiting.Count == 0)
        {
            return;
        }

        List<BankTransaction> payments = await PaymentsOfAsync(context, waiting, transactions, cancellationToken);

        foreach (Bill bill in waiting)
        {
            IEnumerable<(DateOnly On, decimal Paid)> paid = BillCalculator
                .Periods(bill, payments, bill.StartsOn, today, timeZone, today)
                .Where(static x => x.PaidOn is not null)
                .Select(static x => (x.PaidOn!.Value, x.Paid));

            bill.RebuildPriceHistory(BillPriceHistory.FromPayments(paid, bill.TolerancePercent));
        }
    }

    /// <summary>
    /// Takes back each bill's price changes that no payment made, see <see cref="Bill.ForgetPriceChangesNotPaid"/>.
    /// Not for standing orders, whose changes are the bank's amounts.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="bills">The user's bills.</param>
    /// <param name="transactions">The transactions loaded this run, whose matching is newer than what's stored.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task ForgetPriceChangesNotPaidAsync(FinanceTrackerContext context, List<Bill> bills,
        List<BankTransaction> transactions, TimeZoneInfo timeZone, DateOnly today,
        CancellationToken cancellationToken)
    {
        List<Bill> changed = bills
            .Where(static x => x.Source != BillSource.StandingOrder && x.PriceChanges.Count > 0)
            .ToList();

        if (changed.Count == 0)
        {
            return;
        }

        List<BankTransaction> payments = await PaymentsOfAsync(context, changed, transactions, cancellationToken);

        foreach (Bill bill in changed)
        {
            bill.ForgetPriceChangesNotPaid(
                BillCalculator.Periods(bill, payments, bill.StartsOn, today, timeZone, today));
        }
    }

    /// <summary>
    /// The payments of <paramref name="bills"/>, those loaded this run in place of their stored copies, and the
    /// stored ones from before it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="bills">The bills.</param>
    /// <param name="transactions">The transactions loaded this run.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<BankTransaction>> PaymentsOfAsync(FinanceTrackerContext context, List<Bill> bills,
        List<BankTransaction> transactions, CancellationToken cancellationToken)
    {
        List<Guid> billIds = bills.Select(static x => x.Id).ToList();

        List<BankTransaction> stored = await context.BankTransactions.AsNoTracking()
            .Where(x => x.BillPayment != null && x.BillPayment.BillId != null &&
                        billIds.Contains(x.BillPayment.BillId.Value))
            .ToListAsync(cancellationToken);

        HashSet<Guid> loaded = transactions.Select(static x => x.Id).ToHashSet();

        return [.. transactions, .. stored.Where(x => !loaded.Contains(x.Id))];
    }

    /// <summary>
    /// Follows a price change from each bill's latest paid period. Not for standing orders, the bank reports what
    /// their next payment will be, see <see cref="BillSeeder"/>.
    /// </summary>
    /// <param name="bills">The user's bills.</param>
    /// <param name="transactions">The transactions.</param>
    /// <param name="from">The first day to match.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns>How many bills' expected amount changed.</returns>
    private static int FollowPrices(List<Bill> bills, List<BankTransaction> transactions, DateOnly from,
        TimeZoneInfo timeZone, DateOnly today)
    {
        // Periods due near the start may have payments from before it, which weren't loaded
        DateOnly periodsFrom = from.AddDays(BillMatcher.WindowDays);
        int changed = 0;

        foreach (Bill bill in bills)
        {
            if (bill.Source == BillSource.StandingOrder)
            {
                continue;
            }

            BillPeriod? latest = BillCalculator.Periods(bill, transactions, periodsFrom, today, timeZone, today)
                .LastOrDefault(static x => x.PaymentIds.Count > 0);

            if (latest is not null && bill.FollowPrice(latest))
            {
                changed++;
            }
        }

        return changed;
    }
}
