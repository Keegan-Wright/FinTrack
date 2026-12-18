namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Which transactions to give.
/// </summary>
public sealed record PlaidTransactionsOptions
{
    /// <summary>
    /// Only these accounts'.
    /// </summary>
    public IReadOnlyList<string>? AccountIds { get; init; }

    /// <summary>
    /// How many in a page, at most 500.
    /// </summary>
    public int Count { get; init; }

    /// <summary>
    /// How many to skip.
    /// </summary>
    public int Offset { get; init; }
}
