using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One way to sort a page of transactions, see <see cref="TransactionPageRequest.Sorts"/>.
/// </summary>
public class TransactionSort
{
    /// <summary>
    /// What to sort by.
    /// </summary>
    [Description("What to sort by")]
    public TransactionSortColumn Column { get; init; }

    /// <summary>
    /// Whether the biggest, latest or last in the alphabet comes first.
    /// </summary>
    [Description("Whether to sort from the biggest, latest or last in the alphabet")]
    public bool Descending { get; init; }
}
