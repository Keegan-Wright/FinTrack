using System.Diagnostics;
using FinanceTracker.Contracts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Telemetry;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <inheritdoc cref="IAccountSnapshotFetcher"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAccountSnapshotFetcher>]
public sealed class AccountSnapshotFetcher : IAccountSnapshotFetcher
{
    private readonly IBankAggregators _bankAggregators;
    private readonly ILogger<AccountSnapshotFetcher> _logger;

    /// <param name="bankAggregators">Finds the service each connection goes through.</param>
    /// <param name="logger">Its logger.</param>
    public AccountSnapshotFetcher(IBankAggregators bankAggregators, ILogger<AccountSnapshotFetcher> logger)
    {
        _bankAggregators = bankAggregators;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<AccountSnapshot> FetchAccountAsync(BankConnection connection, BankAccount account,
        string authToken, SyncTypes syncFlags, SyncTypes enhancedAuthenticationWindowFlags, DateTime? transactionsFrom,
        ConnectionSyncTally tally, CancellationToken cancellationToken)
    {
        IBankAggregator aggregator = _bankAggregators.For(connection.SyncsThrough);
        string accountId = account.Id.ToString();

        // An aggregator that doesn't give them isn't asked, so the ones stored from another are kept. No flags at all,
        // as All is a flag of its own that taking theirs out of wouldn't clear
        SyncTypes recurringPaymentsFlags = enhancedAuthenticationWindowFlags;

        if (!aggregator.GivesRecurringPayments)
        {
            recurringPaymentsFlags = default;
        }

        Task<List<AccountBalance>?> balances = FetchAsync("Fetch balance", syncFlags,
            SyncTypes.Balance,
            () => aggregator.GetBalancesAsync(account, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingAccountBalance(ex, connection.Id, accountId, connection.UserId), tally);

        Task<List<StandingOrderDetails>?> standingOrders = FetchAsync("Fetch standing orders",
            recurringPaymentsFlags, SyncTypes.StandingOrders,
            () => aggregator.GetStandingOrdersAsync(account, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingStandingOrders(ex, connection.Id, accountId, connection.UserId), tally);

        Task<List<DirectDebitDetails>?> directDebits = FetchAsync("Fetch direct debits",
            recurringPaymentsFlags, SyncTypes.DirectDebits,
            () => aggregator.GetDirectDebitsAsync(account, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingDirectDebits(ex, connection.Id, accountId, connection.UserId), tally);

        Task<List<TransactionDetails>?> transactions = FetchAsync("Fetch transactions", syncFlags,
            SyncTypes.Transactions,
            () => aggregator.GetTransactionsAsync(account, authToken, transactionsFrom, cancellationToken),
            ex => _logger.LogErrorSyncingTransactions(ex, connection.Id, accountId, connection.UserId), tally);

        // Always the full pending list, stored pending rows missing from it are removed as stale
        Task<List<TransactionDetails>?> pendingTransactions = FetchAsync(
            "Fetch pending transactions", syncFlags, SyncTypes.Transactions,
            () => aggregator.GetPendingTransactionsAsync(account, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingPendingTransactions(ex, connection.Id, accountId, connection.UserId), tally);

        await Task.WhenAll(balances, standingOrders, directDebits, transactions, pendingTransactions);

        return new AccountSnapshot(await balances, await standingOrders, await directDebits, await transactions,
            await pendingTransactions);
    }

    /// <inheritdoc/>
    public async Task<AccountSnapshot> FetchCardAsync(BankConnection connection, BankAccount card, string authToken,
        SyncTypes syncFlags, DateTime? transactionsFrom, ConnectionSyncTally tally,
        CancellationToken cancellationToken)
    {
        IBankAggregator aggregator = _bankAggregators.For(connection.SyncsThrough);
        string cardId = card.Id.ToString();

        Task<List<AccountBalance>?> balances = FetchAsync("Fetch balance", syncFlags,
            SyncTypes.Balance,
            () => aggregator.GetBalancesAsync(card, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingAccountBalance(ex, connection.Id, cardId, connection.UserId), tally);

        Task<List<TransactionDetails>?> transactions = FetchAsync("Fetch transactions", syncFlags,
            SyncTypes.Transactions,
            () => aggregator.GetTransactionsAsync(card, authToken, transactionsFrom, cancellationToken),
            ex => _logger.LogErrorSyncingTransactions(ex, connection.Id, cardId, connection.UserId), tally);

        // Always the full pending list, stored pending rows missing from it are removed as stale
        Task<List<TransactionDetails>?> pendingTransactions = FetchAsync(
            "Fetch pending transactions", syncFlags, SyncTypes.Transactions,
            () => aggregator.GetPendingTransactionsAsync(card, authToken, cancellationToken),
            ex => _logger.LogErrorSyncingPendingTransactions(ex, connection.Id, cardId, connection.UserId), tally);

        await Task.WhenAll(balances, transactions, pendingTransactions);

        return new AccountSnapshot(await balances, null, null, await transactions, await pendingTransactions);
    }

    /// <summary>
    /// Fetches one kind of account data in a span named <paramref name="name"/>, tagged with how many items came
    /// back. Returns null when it was not requested or the fetch failed.
    /// </summary>
    /// <typeparam name="T">What's fetched.</typeparam>
    /// <param name="name">The span's name.</param>
    /// <param name="syncFlags">What the sync fetches.</param>
    /// <param name="syncType">What this fetch is.</param>
    /// <param name="fetch">Asks the aggregator.</param>
    /// <param name="onError">Logs a failed fetch.</param>
    /// <param name="tally">Counts the failure.</param>
    private static async Task<List<T>?> FetchAsync<T>(string name, SyncTypes syncFlags, SyncTypes syncType,
        Func<Task<List<T>>> fetch, Action<Exception> onError, ConnectionSyncTally tally)
    {
        if (!syncFlags.Includes(syncType))
        {
            return null;
        }

        using Activity? activity = FinTrackActivitySources.Infrastructure.StartActivity(name);

        try
        {
            List<T> fetched = await fetch();
            activity?.SetTag(TelemetryTags.ItemCount, fetched.Count);

            return fetched;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity.RecordError(ex);
            tally.RecordFetchFailed();
            onError(ex);

            return null;
        }
    }
}
