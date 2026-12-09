namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// What a bulk change did.
/// </summary>
public class ChangedTransactions
{
    /// <summary>
    /// How many transactions it changed.
    /// </summary>
    public int Changed { get; init; }

    /// <summary>
    /// How many it left as they were, as the change doesn't fit them, e.g. a split transaction, whose tags are its
    /// parts', or money in, which isn't expected back.
    /// </summary>
    public int Skipped { get; init; }
}
