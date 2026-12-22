using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// The transactions a filter matches, as the transactions page lists them and a bulk change reaches them.
/// </summary>
internal static class MatchingTransactions
{
    /// <summary>
    /// The facts of every transaction in view matching <paramref name="filter"/>, in no set order. Only the columns
    /// the filters need are read, so the rest aren't decrypted for transactions that aren't shown.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">Who's looking, for their savings goals.</param>
    /// <param name="view">What the user sees.</param>
    /// <param name="filter">The filters.</param>
    /// <param name="customTags">The tags' names, by id.</param>
    /// <param name="timeZone">Where the user is, for the goals' days.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<TransactionFacts>> ReadAsync(FinanceTrackerContext context, Guid userId,
        AccountsInView view, FilterTransactions filter, Dictionary<Guid, string> customTags, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        TransactionCriteria criteria = await TransactionCriteria.From(filter)
            .WithSavingsGoalsAsync(context, userId, timeZone, cancellationToken);

        criteria = await criteria.WithDocumentTextsAsync(context, view, cancellationToken);

        List<TransactionFacts> facts = await TransactionFacts
            .Read(criteria.ApplyServerFilters(context.BankTransactions.InView(view), context, view))
            .ToListAsync(cancellationToken);

        return facts.Where(x => criteria.MatchesClientFilters(x, customTags, view)).ToList();
    }
}
