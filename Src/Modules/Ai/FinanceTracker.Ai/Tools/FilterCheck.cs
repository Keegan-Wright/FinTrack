using FinanceTracker.Ai.Tools.Lookups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools;

/// <inheritdoc cref="IFilterCheck"/>
/// <param name="transactionsService">Gives the user's tags.</param>
/// <param name="accountReader">Gives the user's accounts.</param>
public sealed class FilterCheck(ITransactionsService transactionsService, IAccountReader accountReader)
    : IFilterCheck
{
    /// <inheritdoc/>
    public async Task<CheckedFilters> CheckAsync(AskedFilters asked, CancellationToken cancellationToken)
    {
        CheckedFilters accounts = await CheckAccountsAsync(asked.AccountIds, asked.Banks, cancellationToken);

        if (accounts.Refusal is not null || asked.Tags is not { Count: > 0 } tags)
        {
            return accounts;
        }

        List<string> own = await OwnTagsAsync(cancellationToken);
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

            return Refused(new ToolRefusal(problem, own));
        }

        return accounts with { Tags = found.Distinct().ToList() };
    }

    /// <inheritdoc/>
    public async Task<List<string>> TagsNamedAsync(string? text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return Matching(await OwnTagsAsync(cancellationToken), text.Trim());
    }

    /// <inheritdoc/>
    public async Task<CheckedFilters> CheckAccountsAsync(List<Guid>? accountIds, List<string>? banks,
        CancellationToken cancellationToken)
    {
        bool byAccount = accountIds is { Count: > 0 };
        bool byBank = banks is { Count: > 0 };

        if (!byAccount && !byBank)
        {
            return new CheckedFilters(null, null, null);
        }

        List<AccountInfo> own = await accountReader.GetAccountsAsync(cancellationToken);

        if (byAccount && accountIds!.Exists(id => !own.Exists(x => x.Id == id)))
        {
            return Refused(new ToolRefusal(
                "The user has no account with one of those ids, so nothing was looked up. Call again with the ids of " +
                "the accounts from this list that fit.", Accounts: ToFound(own)));
        }

        List<string> unknown = [];

        if (byBank)
        {
            unknown = banks!.FindAll(bank => !own.Exists(x => NameMatch.IsBank(x.Bank, bank)));
        }

        if (unknown.Count > 0)
        {
            return Refused(new ToolRefusal(
                $"The user has no account with a bank called {string.Join(" or ", unknown)}, so nothing was looked " +
                "up. Call again with the banks from this list that fit, or tell them none fits.")
            {
                Banks = own.Select(static x => x.Bank).Distinct().ToList()
            });
        }

        List<AccountInfo> chosen = own.FindAll(x => (!byAccount || accountIds!.Contains(x.Id))
                                                    && (!byBank || banks!.Exists(b => NameMatch.IsBank(x.Bank, b))));

        if (chosen.Count == 0)
        {
            return Refused(new ToolRefusal(
                "None of those accounts is with those banks, so nothing was looked up. Call again with the accounts " +
                "or the banks alone.", Accounts: ToFound(own)));
        }

        return new CheckedFilters(null, chosen, null);
    }

    /// <summary>
    /// The user's tags.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<string>> OwnTagsAsync(CancellationToken cancellationToken)
    {
        List<string> own = [];

        await foreach (TransactionTagFilter tag in transactionsService
            .GetTagsForTransactionFiltersAsync(cancellationToken))
        {
            own.Add(tag.Tag);
        }

        return own;
    }

    /// <summary>
    /// Filters that can't be used.
    /// </summary>
    /// <param name="refusal">Why.</param>
    private static CheckedFilters Refused(ToolRefusal refusal) => new(null, null, refusal);

    /// <summary>
    /// Accounts to choose from.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    private static List<AccountFound> ToFound(List<AccountInfo> accounts) =>
        accounts.ConvertAll(static x => new AccountFound(x.Id, x.Name, x.Bank));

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
}
