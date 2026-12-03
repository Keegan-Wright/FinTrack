namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One page of transactions, see <see cref="TransactionPageRequest"/>.
/// </summary>
public class TransactionPage
{
    /// <summary>
    /// The page's transactions, in order.
    /// </summary>
    public IReadOnlyList<Transaction> Transactions { get; init; } = [];

    /// <summary>
    /// How many transactions match, on every page.
    /// </summary>
    public int TotalCount { get; init; }
}
