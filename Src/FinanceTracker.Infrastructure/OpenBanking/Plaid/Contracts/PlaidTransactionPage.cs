namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A page of transactions, from <c>POST /transactions/get</c>.
/// </summary>
public sealed record PlaidTransactionPage
{
    /// <summary>
    /// The transactions.
    /// </summary>
    public List<PlaidTransaction> Transactions { get; init; } = [];

    /// <summary>
    /// How many there are across every page.
    /// </summary>
    public int TotalTransactions { get; init; }
}
