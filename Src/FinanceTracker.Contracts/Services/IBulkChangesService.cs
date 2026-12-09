using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// One change to many transactions at once, with the same checks as changing each one, all saved together or none.
/// </summary>
public interface IBulkChangesService
{
    /// <summary>
    /// Makes <paramref name="request"/>'s change to each of its transactions the user can change. Those they can only
    /// see, and those the change doesn't fit, are left as they are and counted. Validate the request with
    /// <see cref="Validation.ChangeTransactionsValidator"/> first.
    /// </summary>
    /// <param name="request">The change, and which transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed, and how many it left.</returns>
    /// <exception cref="NotFoundException">A tag, bill or debt the user can't use.</exception>
    /// <exception cref="InvalidOperationException">The filter matches more than
    /// <see cref="ChangeTransactions.MaxTransactions"/>.</exception>
    Task<ChangedTransactions> ChangeAsync(ChangeTransactions request, CancellationToken cancellationToken);
}
