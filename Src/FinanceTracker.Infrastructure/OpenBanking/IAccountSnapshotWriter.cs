using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Puts what was fetched for an account or card into the database. Its balance, standing orders, direct debits and
/// transactions, with the sync log entries that say what was refreshed.
/// </summary>
public interface IAccountSnapshotWriter
{
    /// <summary>
    /// Applies <paramref name="snapshot"/> to <paramref name="account"/>. Transactions are added or updated, and
    /// pending ones the bank no longer reports are removed. When they've come through another aggregator before,
    /// booked ones already stored under its ids aren't added again. Tracked changes, saved by the caller.
    /// </summary>
    /// <param name="context">The context to save through.</param>
    /// <param name="account">The account or card.</param>
    /// <param name="aggregator">The aggregator it was fetched through.</param>
    /// <param name="snapshot">What was fetched.</param>
    /// <param name="syncedAt">When the sync started.</param>
    /// <param name="tally">Counts what the sync does.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ApplyAsync(FinanceTrackerContext context, BankAccount account, BankAggregator aggregator,
        AccountSnapshot snapshot, DateTime syncedAt, ConnectionSyncTally tally, CancellationToken cancellationToken);
}
