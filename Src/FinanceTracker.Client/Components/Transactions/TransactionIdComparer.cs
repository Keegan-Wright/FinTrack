using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// Takes two transactions as the same one when they have the same id, e.g. a transaction before and after it's tagged.
/// </summary>
public sealed class TransactionIdComparer : IEqualityComparer<Transaction>
{
    /// <summary>
    /// The one to use, it holds nothing.
    /// </summary>
    public static TransactionIdComparer Instance { get; } = new();

    /// <inheritdoc/>
    public bool Equals(Transaction? x, Transaction? y) => x?.TransactionId == y?.TransactionId;

    /// <inheritdoc/>
    public int GetHashCode(Transaction obj) => obj.TransactionId.GetHashCode();
}
