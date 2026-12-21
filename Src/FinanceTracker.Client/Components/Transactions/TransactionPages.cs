using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// The pages of transactions fetched for one search and sorting, so scrolling back over them doesn't fetch them again.
/// The transactions page's grid and phone list read through it as they scroll, a page at a time.
/// </summary>
public sealed class TransactionPages
{
    /// <summary>
    /// How many transactions a page has.
    /// </summary>
    public const int PageSize = 50;

    private readonly Dictionary<int, List<Transaction>> _pages = [];
    private IReadOnlyList<TransactionSort> _sorts = [];

    /// <summary>
    /// Counts each clear, so a page fetched before one isn't kept after it.
    /// </summary>
    private int _generation;

    /// <summary>
    /// How many match, null until a page has been fetched.
    /// </summary>
    public int? TotalCount { get; private set; }

    /// <summary>
    /// Whether nothing has been fetched since the last clear.
    /// </summary>
    public bool IsEmpty => _pages.Count == 0;

    /// <summary>
    /// Lets go of every page, as for new filters or after a sync.
    /// </summary>
    public void Clear()
    {
        _pages.Clear();
        TotalCount = null;
        _generation++;
    }

    /// <summary>
    /// The transactions from <paramref name="start"/>, fetching the pages they're on that haven't been fetched.
    /// Sorted differently from last time, the pages so far are let go of first.
    /// </summary>
    /// <param name="start">The first one's position, from 0.</param>
    /// <param name="count">How many are wanted. Fewer come back past the last one.</param>
    /// <param name="sorts">How they're sorted, newest first when there are none.</param>
    /// <param name="fetchPage">Fetches a page, from 0, sorted by <paramref name="sorts"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransactionPage> RangeAsync(int start, int count, IReadOnlyList<TransactionSort> sorts,
        Func<int, CancellationToken, Task<TransactionPage>> fetchPage, CancellationToken cancellationToken)
    {
        if (!IsSortedBy(sorts))
        {
            Clear();
            _sorts = sorts;
        }

        int firstPage = start / PageSize;
        int lastPage = (start + Math.Max(count, 1) - 1) / PageSize;
        List<Transaction> onPages = [];

        for (int page = firstPage; page <= lastPage && !IsPastTheEnd(page); page++)
        {
            onPages.AddRange(await PageAsync(page, fetchPage, cancellationToken));
        }

        return new TransactionPage
        {
            Transactions = onPages.Skip(start - firstPage * PageSize).Take(count).ToList(),
            TotalCount = TotalCount ?? 0
        };
    }

    /// <summary>
    /// Swaps a transaction for its new version, when it's on a page fetched.
    /// </summary>
    /// <param name="updated">As it is now.</param>
    /// <returns>Whether it was there.</returns>
    public bool Replace(Transaction updated)
    {
        foreach (List<Transaction> page in _pages.Values)
        {
            int index = page.FindIndex(x => x.TransactionId == updated.TransactionId);

            if (index >= 0)
            {
                page[index] = updated;

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A page, fetched unless it has been already. Kept unless the pages were let go of while it was fetched.
    /// </summary>
    private async Task<List<Transaction>> PageAsync(int page,
        Func<int, CancellationToken, Task<TransactionPage>> fetchPage, CancellationToken cancellationToken)
    {
        if (_pages.TryGetValue(page, out List<Transaction>? kept))
        {
            return kept;
        }

        int generation = _generation;
        TransactionPage fetched = await fetchPage(page, cancellationToken);
        List<Transaction> transactions = fetched.Transactions.ToList();

        if (generation == _generation)
        {
            _pages[page] = transactions;
            TotalCount = fetched.TotalCount;
        }

        return transactions;
    }

    /// <summary>
    /// Whether a page starts after the last transaction, known once one page has been fetched.
    /// </summary>
    private bool IsPastTheEnd(int page) => TotalCount is { } total && page * PageSize >= total;

    /// <summary>
    /// Whether the pages so far were sorted by <paramref name="sorts"/>.
    /// </summary>
    private bool IsSortedBy(IReadOnlyList<TransactionSort> sorts)
    {
        if (sorts.Count != _sorts.Count)
        {
            return false;
        }

        for (int index = 0; index < sorts.Count; index++)
        {
            if (sorts[index].Column != _sorts[index].Column || sorts[index].Descending != _sorts[index].Descending)
            {
                return false;
            }
        }

        return true;
    }
}
