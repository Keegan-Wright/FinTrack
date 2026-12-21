using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <inheritdoc cref="IAccountSnapshotWriter"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAccountSnapshotWriter>]
public sealed class AccountSnapshotWriter : IAccountSnapshotWriter
{
    private readonly ILogger<AccountSnapshotWriter> _logger;

    /// <param name="logger">Its logger.</param>
    public AccountSnapshotWriter(ILogger<AccountSnapshotWriter> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task ApplyAsync(FinanceTrackerContext context, BankAccount account, BankAggregator aggregator,
        AccountSnapshot snapshot, DateTime syncedAt, ConnectionSyncTally tally, CancellationToken cancellationToken)
    {
        if (snapshot.Balances is not null)
        {
            if (snapshot.Balances.FirstOrDefault() is { } balance)
            {
                account.UpdateBalance(balance.Available, balance.Current, balance.AsOf, balance.CreditLimit);
            }

            context.SyncLog.Add(account.RecordSync(SyncType.Balance, syncedAt));
        }

        if (snapshot.StandingOrders is not null)
        {
            account.SyncStandingOrders(snapshot.StandingOrders);
            context.SyncLog.Add(account.RecordSync(SyncType.StandingOrders, syncedAt));
        }

        if (snapshot.DirectDebits is not null)
        {
            account.SyncDirectDebits(snapshot.DirectDebits);
            context.SyncLog.Add(account.RecordSync(SyncType.DirectDebits, syncedAt));
        }

        if (snapshot.Transactions is null && snapshot.PendingTransactions is null)
        {
            return;
        }

        // Pending first so a transaction reported as both is stored as booked
        Dictionary<string, TransactionDetails> incoming = [];

        foreach (TransactionDetails pending in snapshot.PendingTransactions ?? [])
        {
            incoming[pending.ExternalId] = pending;
        }

        foreach (TransactionDetails booked in snapshot.Transactions ?? [])
        {
            incoming[booked.ExternalId] = booked;
        }

        List<string> externalIds = incoming.Keys.ToList();

        Dictionary<string, BankTransaction> existing = await context.BankTransactions
            .Where(x => x.AccountId == account.Id)
            .WhereEncryptedIn(x => x.ExternalId, externalIds, context)
            .ToDictionaryAsync(static x => x.ExternalId, cancellationToken);

        HashSet<string> storedThroughAnother = [];
        bool aggregatorChanged = account.TransactionsSyncedThrough is { } before && before != aggregator;

        if (aggregatorChanged && snapshot.Transactions is not null)
        {
            List<TransactionDetails> unknown = snapshot.Transactions
                .Where(x => !existing.ContainsKey(x.ExternalId))
                .ToList();

            storedThroughAnother = await StoredThroughAnotherAsync(context, account, unknown, incoming.Keys,
                cancellationToken);
        }

        foreach (TransactionDetails details in incoming.Values)
        {
            if (existing.TryGetValue(details.ExternalId, out BankTransaction? transaction))
            {
                if (transaction.UpdateFromSync(details))
                {
                    tally.TransactionsUpdated++;
                }
            }
            else if (!storedThroughAnother.Contains(details.ExternalId))
            {
                // One already stored under another aggregator's id isn't added again
                context.BankTransactions.Add(BankTransaction.Import(account, details));
                tally.TransactionsAdded++;
            }
        }

        // A failed pending fetch is null, so stored pending rows are only removed against a list we actually got
        if (snapshot.PendingTransactions is not null)
        {
            tally.PendingRemoved +=
                await RemoveStalePendingTransactionsAsync(context, account, incoming.Keys, cancellationToken);
        }

        // Only once booked transactions are in, the log marks where the next sync fetches from
        if (snapshot.Transactions is not null)
        {
            context.SyncLog.Add(account.RecordSync(SyncType.Transactions, syncedAt));
            account.RecordTransactionsSyncedThrough(aggregator);
        }
    }

    /// <summary>
    /// Of the booked transactions <paramref name="unknown"/> by id, those already stored from another aggregator,
    /// whose ids for the same transactions differ. Each is paired with one stored on the same day for the same
    /// amount that this fetch doesn't report by id, each stored one paired once.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="account">The account or card.</param>
    /// <param name="unknown">The booked transactions fetched that aren't stored under their ids.</param>
    /// <param name="incomingExternalIds">The ids of everything fetched.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Their ids.</returns>
    private static async Task<HashSet<string>> StoredThroughAnotherAsync(FinanceTrackerContext context,
        BankAccount account, List<TransactionDetails> unknown, IReadOnlyCollection<string> incomingExternalIds,
        CancellationToken cancellationToken)
    {
        if (unknown.Count == 0)
        {
            return [];
        }

        DateTime from = unknown.Min(static x => x.OccurredAt);
        DateTime to = unknown.Max(static x => x.OccurredAt);

        // Dates and ids are encrypted, so it's narrowed by day and compared in memory
        List<BankTransaction> unmatched = (await context.BankTransactions
                .Where(x => x.AccountId == account.Id && !x.IsPending)
                .WhereEncryptedDayBetween(x => x.OccurredAt, from, to, context)
                .ToListAsync(cancellationToken))
            .Where(x => !incomingExternalIds.Contains(x.ExternalId))
            .ToList();

        HashSet<string> stored = [];

        foreach (TransactionDetails details in unknown)
        {
            BankTransaction? same = unmatched.Find(x =>
                DateOnly.FromDateTime(x.OccurredAt) == DateOnly.FromDateTime(details.OccurredAt)
                && x.Amount == details.Amount);

            if (same is not null)
            {
                unmatched.Remove(same);
                stored.Add(details.ExternalId);
            }
        }

        return stored;
    }

    /// <summary>
    /// Removes pending transactions the provider no longer reports. A bank can settle a pending transaction under a
    /// different id, which would otherwise leave the pending copy counted alongside the booked one.
    /// </summary>
    /// <param name="context">The context to save through.</param>
    /// <param name="account">The account or card.</param>
    /// <param name="reportedExternalIds">The pending transactions the bank still reports.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were removed.</returns>
    private async Task<int> RemoveStalePendingTransactionsAsync(FinanceTrackerContext context, BankAccount account,
        IReadOnlyCollection<string> reportedExternalIds, CancellationToken cancellationToken)
    {
        // ExternalId is encrypted, so the account's pending rows are loaded and compared in memory
        List<BankTransaction> stale = (await context.BankTransactions
                .Where(x => x.AccountId == account.Id && x.IsPending)
                .ToListAsync(cancellationToken))
            .Where(x => !reportedExternalIds.Contains(x.ExternalId))
            .ToList();

        if (stale.Count == 0)
        {
            return 0;
        }

        context.BankTransactions.RemoveRange(stale);
        _logger.LogRemovedStalePendingTransactions(stale.Count, account.Id, account.UserId);

        return stale.Count;
    }
}
