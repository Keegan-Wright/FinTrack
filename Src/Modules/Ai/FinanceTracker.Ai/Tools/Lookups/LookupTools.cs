using System.ComponentModel;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Ai.Tools.Lookups;

/// <summary>
/// Tools that list the words the other tools can filter by.
/// </summary>
/// <param name="transactionsService">Reads the user's tags.</param>
public sealed class LookupTools(ITransactionsService transactionsService)
{
    /// <summary>
    /// The tags on the user's transactions.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("list_tags")]
    [Description("Lists the tags on the user's transactions, such as Groceries or Takeaways. Tags are how " +
        "spending is grouped, use these names in the other tools' tag filters.")]
    public async Task<List<string>> ListTagsAsync(CancellationToken cancellationToken)
    {
        List<string> tags = [];

        await foreach (TransactionTagFilter tag in transactionsService
            .GetTagsForTransactionFiltersAsync(cancellationToken))
        {
            tags.Add(tag.Tag);
        }

        return tags;
    }
}
