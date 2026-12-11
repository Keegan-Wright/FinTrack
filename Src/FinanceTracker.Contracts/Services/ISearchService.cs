using FinanceTracker.Contracts.Search;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// What search needs from the server. That's the names of the user's things, searched in the browser, and their
/// recent searches. Transactions are searched with <see cref="ITransactionsService.GetTransactionPageAsync"/>.
/// </summary>
public interface ISearchService
{
    /// <summary>
    /// The names of the things the user can see, their own and those shared with them. Those are accounts, tags,
    /// budgets, savings goals, bills, debts and household members.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<SearchName>> GetNamesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The user's last few searches, newest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<string>> GetRecentSearchesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Puts a search first among the user's recent ones. Validate the request with
    /// <see cref="Validation.RememberSearchValidator"/> first.
    /// </summary>
    /// <param name="request">What they searched for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Their recent searches, newest first.</returns>
    Task<List<string>> RememberSearchAsync(RememberSearch request, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets the user's recent searches.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ClearRecentSearchesAsync(CancellationToken cancellationToken);
}
