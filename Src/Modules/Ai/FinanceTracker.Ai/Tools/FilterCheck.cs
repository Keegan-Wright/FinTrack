using FinanceTracker.Ai.Tools.Lookups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Checks the tags and accounts a tool was asked for against the user's own.
/// </summary>
internal static class FilterCheck
{
    /// <summary>
    /// The tags by the user's own names for them, ignoring capital letters, or why they or the accounts can't be used.
    /// </summary>
    /// <param name="transactionsService">Gives the user's tags and accounts.</param>
    /// <param name="tags">The tags asked for, null or empty for all.</param>
    /// <param name="accountIds">The accounts asked for, null or empty for all.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<CheckedFilters> CheckAsync(ITransactionsService transactionsService, List<string>? tags,
        List<Guid>? accountIds, CancellationToken cancellationToken)
    {
        if (await RefuseAccountsAsync(transactionsService, accountIds, cancellationToken) is { } refusal)
        {
            return new CheckedFilters(null, refusal);
        }

        if (tags is not { Count: > 0 })
        {
            return new CheckedFilters(null, null);
        }

        List<string> own = [];
        await foreach (TransactionTagFilter tag in transactionsService
            .GetTagsForTransactionFiltersAsync(cancellationToken))
        {
            own.Add(tag.Tag);
        }

        List<string> found = [];
        List<string> unknown = [];
        foreach (string tag in tags)
        {
            List<string> matching = Matching(own, tag.Trim());
            found.AddRange(matching);
            if (matching.Count == 0)
            {
                unknown.Add(tag);
            }
        }

        if (unknown.Count > 0)
        {
            string problem = $"The user has no tag called {string.Join(" or ", unknown)}, so nothing was looked up. " +
                             "This doesn't mean they spent nothing. Call again with the tags from this list that " +
                             "fit, or tell them none fits.";
            return new CheckedFilters(null, new ToolRefusal(problem, own, null));
        }

        return new CheckedFilters(found.Distinct().ToList(), null);
    }

    /// <summary>
    /// The user's tags with a name, the one spelt just so when there is one, otherwise any that differ only in
    /// capital letters.
    /// </summary>
    /// <param name="own">The user's tags.</param>
    /// <param name="tag">The name.</param>
    private static List<string> Matching(List<string> own, string tag)
    {
        if (own.Contains(tag))
        {
            return [tag];
        }

        return own.FindAll(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Why the accounts can't be used, null when they can.
    /// </summary>
    /// <param name="transactionsService">Gives the user's accounts.</param>
    /// <param name="accountIds">The accounts asked for, null or empty for all.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<ToolRefusal?> RefuseAccountsAsync(ITransactionsService transactionsService,
        List<Guid>? accountIds, CancellationToken cancellationToken)
    {
        if (accountIds is not { Count: > 0 })
        {
            return null;
        }

        List<AccountFound> own = [];
        await foreach (TransactionAccountFilter account in transactionsService
            .GetAccountsForTransactionFiltersAsync(cancellationToken))
        {
            own.Add(new AccountFound(account.AccountId, account.AccountName));
        }

        if (accountIds.All(id => own.Exists(x => x.Id == id)))
        {
            return null;
        }

        return new ToolRefusal("The user has no account with one of those ids, so nothing was looked up. Call again " +
                               "with the ids of the accounts from this list that fit.", null, own);
    }
}
