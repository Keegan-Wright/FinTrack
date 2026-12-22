using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Sharing;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// Puts transactions in the order a list shows them. Their dates and the rest are encrypted, so this is done once
/// they're decrypted rather than in the database.
/// </summary>
internal static class TransactionOrder
{
    /// <summary>
    /// Newest first. Postgres returns rows in no set order, so transactions at the same time are ordered by id too,
    /// or the list could shuffle between loads.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    public static List<ITransactionFacts> Newest(IEnumerable<ITransactionFacts> transactions) =>
        transactions.OrderByDescending(static x => x.OccurredAt).ThenByDescending(static x => x.Id).ToList();

    /// <summary>
    /// Sorted by each of <paramref name="sorts"/> in turn, then newest first, see <see cref="Newest"/>.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="sorts">How to sort them, the first first.</param>
    /// <param name="view">What the user sees, for the descriptions and the accounts they're shown under.</param>
    /// <param name="accountNames">The accounts' names, by id.</param>
    public static List<ITransactionFacts> Sort(IEnumerable<ITransactionFacts> transactions,
        IReadOnlyList<TransactionSort> sorts, AccountsInView view, IReadOnlyDictionary<Guid, string> accountNames)
    {
        IOrderedEnumerable<ITransactionFacts>? ordered = null;

        foreach (TransactionSort sort in sorts)
        {
            ordered = sort.Column switch
            {
                TransactionSortColumn.Description => By(transactions, ordered, view.DescriptionOf,
                    StringComparer.CurrentCultureIgnoreCase, sort.Descending),
                TransactionSortColumn.Account => By(transactions, ordered,
                    x => accountNames.GetValueOrDefault(view.ShownAs(x.AccountId), string.Empty),
                    StringComparer.CurrentCultureIgnoreCase, sort.Descending),
                TransactionSortColumn.Category => By(transactions, ordered, static x => x.Category,
                    StringComparer.CurrentCultureIgnoreCase, sort.Descending),
                TransactionSortColumn.Amount => By(transactions, ordered, static x => x.Amount,
                    Comparer<decimal>.Default, sort.Descending),
                _ => By(transactions, ordered, static x => x.OccurredAt, Comparer<DateTime>.Default, sort.Descending)
            };
        }

        if (ordered is null)
        {
            return Newest(transactions);
        }

        return ordered.ThenByDescending(static x => x.OccurredAt).ThenByDescending(static x => x.Id).ToList();
    }

    /// <summary>
    /// <paramref name="transactions"/> ordered by <paramref name="key"/>, or <paramref name="ordered"/> ordered by
    /// it next when they've been ordered already.
    /// </summary>
    private static IOrderedEnumerable<ITransactionFacts> By<TKey>(IEnumerable<ITransactionFacts> transactions,
        IOrderedEnumerable<ITransactionFacts>? ordered, Func<ITransactionFacts, TKey> key, IComparer<TKey> comparer,
        bool descending)
    {
        if (ordered is null)
        {
            if (descending)
            {
                return transactions.OrderByDescending(key, comparer);
            }

            return transactions.OrderBy(key, comparer);
        }

        if (descending)
        {
            return ordered.ThenByDescending(key, comparer);
        }

        return ordered.ThenBy(key, comparer);
    }
}
