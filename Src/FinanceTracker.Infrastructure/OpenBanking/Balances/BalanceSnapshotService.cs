using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.OpenBanking.Balances;

/// <inheritdoc cref="IBalanceSnapshotService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBalanceSnapshotService>]
public class BalanceSnapshotService : ServiceBase<BalanceSnapshotService>, IBalanceSnapshotService
{
    private readonly TimeProvider _timeProvider;
    private readonly FinTrackMetrics _metrics;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="metrics">Records its metrics.</param>
    public BalanceSnapshotService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BalanceSnapshotService> logger,
        TimeProvider timeProvider, FinTrackMetrics metrics) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _metrics = metrics;
    }

    /// <inheritdoc/>
    public async Task<NetWorthSnapshot?> SnapshotAsync(DateOnly day, DateTime balancesSyncedFrom,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Balances are encrypted, so accounts without one are left out in memory
        List<BankAccount> accounts = await context.BankAccounts.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<BankAccount> withBalance = accounts.Where(static x => x.Balance is not null).ToList();

        if (withBalance.Count == 0)
        {
            Logger.LogNoBalancesToSnapshot(UserId, day);
            CurrentActivity.Tag((TelemetryTags.SnapshotsRefreshed, 0), (TelemetryTags.SnapshotsStale, 0));

            return null;
        }

        List<Guid> accountIds = withBalance.Select(static x => x.Id).ToList();

        HashSet<Guid> refreshed = (await context.SyncLog
                .Where(x => accountIds.Contains(x.AccountId) && x.Type == SyncType.Balance &&
                            x.OccurredAt >= balancesSyncedFrom)
                .Select(static x => x.AccountId)
                .Distinct()
                .ToListAsync(cancellationToken))
            .ToHashSet();

        Dictionary<Guid, BalanceSnapshot> snapshots = await context.BalanceSnapshots.OwnedBy(UserId)
            .Where(x => x.Date == day)
            .ToDictionaryAsync(static x => x.AccountId, cancellationToken);

        foreach (BankAccount account in withBalance)
        {
            bool synced = refreshed.Contains(account.Id);

            if (snapshots.TryGetValue(account.Id, out BalanceSnapshot? snapshot))
            {
                snapshot.Refresh(account, synced);
                continue;
            }

            snapshot = account.SnapshotBalance(day, synced);
            context.BalanceSnapshots.Add(snapshot);
            snapshots.Add(account.Id, snapshot);
        }

        List<BalanceSnapshot> balances = snapshots.Values.ToList();
        decimal debts = await DebtsOwedAsync(context, day, cancellationToken);

        // Money isn't converted, so an account in another currency is left out of net worth
        HashSet<Guid> otherCurrencies = OtherCurrencyAccounts.Of(accounts);
        List<BalanceSnapshot> counted = balances.Where(x => !otherCurrencies.Contains(x.AccountId)).ToList();

        NetWorthSnapshot? netWorth = await context.NetWorthSnapshots.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Date == day, cancellationToken);

        if (netWorth is null)
        {
            netWorth = new NetWorthSnapshot(UserId, day, counted, debts);
            context.NetWorthSnapshots.Add(netWorth);
        }
        else
        {
            netWorth.Total(counted, debts);
        }

        await context.SaveChangesAsync(cancellationToken);

        int stale = balances.Count(static x => x.IsStale);
        Logger.LogSnapshotBalances(UserId, day, refreshed.Count, stale);

        CurrentActivity.Tag(
            (TelemetryTags.SnapshotsRefreshed, refreshed.Count),
            (TelemetryTags.SnapshotsStale, stale));

        _metrics.SnapshotsRefreshed(refreshed.Count);

        return netWorth;
    }

    /// <inheritdoc/>
    public async Task<int> BackfillAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<BankAccount> accounts = (await context.BankAccounts.OwnedBy(UserId)
                .ToListAsync(cancellationToken))
            .Where(static x => !x.HistoryBackfilled && x.Balance is not null)
            .ToList();

        if (accounts.Count == 0)
        {
            CurrentActivity.Tag((TelemetryTags.Accounts, 0), (TelemetryTags.Days, 0));

            return 0;
        }

        List<Guid> accountIds = accounts.Select(static x => x.Id).ToList();

        ILookup<Guid, BankTransaction> transactions = (await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
                .Where(x => accountIds.Contains(x.AccountId))
                .ToListAsync(cancellationToken))
            .ToLookup(static x => x.AccountId);

        ILookup<Guid, BalanceSnapshot> snapshots = (await context.BalanceSnapshots.OwnedBy(UserId).AsNoTracking()
                .Where(x => accountIds.Contains(x.AccountId))
                .ToListAsync(cancellationToken))
            .ToLookup(static x => x.AccountId);

        List<BalanceSnapshot> derived = [];

        foreach (BankAccount account in accounts)
        {
            IReadOnlyList<BalanceSnapshot> accountDerived = BalanceHistory.Backfill(account,
                snapshots[account.Id].ToList(), transactions[account.Id], _timeProvider.LocalTimeZone);

            context.BalanceSnapshots.AddRange(accountDerived);
            derived.AddRange(accountDerived);
            account.MarkHistoryBackfilled();
        }

        HashSet<DateOnly> days = derived.Select(static x => x.Date).ToHashSet();

        await RetotalAsync(context, derived, [], days, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogBackfilledBalanceHistory(UserId, accounts.Count, days.Count);
        CurrentActivity.Tag((TelemetryTags.Accounts, accounts.Count), (TelemetryTags.Days, days.Count));

        return days.Count;
    }

    /// <inheritdoc/>
    public async Task<int> RebuildHistoryAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankAccount? account = await context.BankAccounts.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);

        // Balances are encrypted, so whether there's one to work back from is known once loaded
        if (account?.Balance is null)
        {
            return 0;
        }

        List<BalanceSnapshot> snapshots = await context.BalanceSnapshots.OwnedBy(UserId)
            .Where(x => x.AccountId == accountId)
            .ToListAsync(cancellationToken);

        List<BalanceSnapshot> replaced = snapshots.Where(static x => IsDerived(x)).ToList();
        List<BalanceSnapshot> kept = snapshots.Where(static x => !IsDerived(x)).ToList();
        context.BalanceSnapshots.RemoveRange(replaced);

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .ToListAsync(cancellationToken);

        IReadOnlyList<BalanceSnapshot> derived =
            BalanceHistory.Backfill(account, kept, transactions, _timeProvider.LocalTimeZone);

        context.BalanceSnapshots.AddRange(derived);
        account.MarkHistoryBackfilled();

        HashSet<DateOnly> days = derived.Select(static x => x.Date).ToHashSet();
        days.UnionWith(replaced.Select(static x => x.Date));
        HashSet<Guid> removed = replaced.Select(static x => x.Id).ToHashSet();

        await RetotalAsync(context, derived.ToList(), removed, days, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogBackfilledBalanceHistory(UserId, 1, derived.Count);

        return derived.Count;
    }

    /// <summary>
    /// Whether the snapshot was worked out from transactions rather than synced.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    private static bool IsDerived(BalanceSnapshot snapshot) => snapshot.Source == BalanceSnapshotSource.Derived;

    /// <summary>
    /// Totals each of <paramref name="days"/>' net worth again from all its balances, adding the days that had none,
    /// and taking away the days left with none. Tracked changes, saved by the caller.
    /// </summary>
    /// <param name="context">The context to save through.</param>
    /// <param name="derived">The snapshots worked out from transactions.</param>
    /// <param name="removed">The snapshots being removed, still stored until the caller saves.</param>
    /// <param name="days">The days to total again.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RetotalAsync(FinanceTrackerContext context, List<BalanceSnapshot> derived,
        HashSet<Guid> removed, HashSet<DateOnly> days, CancellationToken cancellationToken)
    {
        if (days.Count == 0)
        {
            return;
        }

        List<BalanceSnapshot> stored = await context.BalanceSnapshots.OwnedBy(UserId).AsNoTracking()
            .Where(x => days.Contains(x.Date))
            .ToListAsync(cancellationToken);

        ILookup<DateOnly, BalanceSnapshot> balances = stored
            .Where(x => !removed.Contains(x.Id))
            .Concat(derived)
            .ToLookup(static x => x.Date);

        Dictionary<DateOnly, NetWorthSnapshot> netWorths = await context.NetWorthSnapshots.OwnedBy(UserId)
            .Where(x => days.Contains(x.Date))
            .ToDictionaryAsync(static x => x.Date, cancellationToken);

        DebtsOwed debts = await LoadDebtsAsync(context, cancellationToken);

        // Money isn't converted, so an account in another currency is left out of net worth
        HashSet<Guid> otherCurrencies = await OtherCurrencyAccounts.LoadAsync(context,
            stored.Concat(derived).Select(static x => x.AccountId), cancellationToken);

        foreach (DateOnly day in days)
        {
            List<BalanceSnapshot> dayBalances = balances[day].ToList();
            decimal owed = debts.On(day);
            netWorths.TryGetValue(day, out NetWorthSnapshot? netWorth);

            // An account's history worked out again can start later than before, leaving days with no balance at all
            if (dayBalances.Count == 0)
            {
                if (netWorth is not null)
                {
                    context.NetWorthSnapshots.Remove(netWorth);
                }

                continue;
            }

            List<BalanceSnapshot> counted = dayBalances.Where(x => !otherCurrencies.Contains(x.AccountId)).ToList();

            if (netWorth is not null)
            {
                netWorth.Total(counted, owed);
                continue;
            }

            context.NetWorthSnapshots.Add(new NetWorthSnapshot(UserId, day, counted, owed));
        }
    }

    /// <summary>
    /// What the debts not linked to an account owed on <paramref name="day"/>. Linked ones are in their account's
    /// balance already.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="day">The day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<decimal> DebtsOwedAsync(FinanceTrackerContext context, DateOnly day,
        CancellationToken cancellationToken) =>
        (await LoadDebtsAsync(context, cancellationToken)).On(day);

    /// <summary>
    /// Loads the user's debts not linked to an account and the payments on them.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DebtsOwed> LoadDebtsAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        List<Debt> debts = await context.Debts.OwnedBy(UserId).AsNoTracking()
            .Where(static x => x.AccountId == null)
            .ToListAsync(cancellationToken);

        if (debts.Count == 0)
        {
            return new DebtsOwed([], [], _timeProvider.LocalTimeZone);
        }

        List<BankTransaction> payments = await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
            .Where(static x => x.DebtPayment != null && x.DebtPayment.DebtId != null)
            .ToListAsync(cancellationToken);

        return new DebtsOwed(debts, payments, _timeProvider.LocalTimeZone);
    }
}
