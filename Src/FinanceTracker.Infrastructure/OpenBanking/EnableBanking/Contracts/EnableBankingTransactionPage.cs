namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A page of an account's transactions, from <c>GET /accounts/{id}/transactions</c>.
/// </summary>
public sealed record EnableBankingTransactionPage
{
    /// <summary>
    /// The transactions.
    /// </summary>
    public List<EnableBankingTransaction> Transactions { get; init; } = [];

    /// <summary>
    /// Asks for the next page, null on the last.
    /// </summary>
    public string? ContinuationKey { get; init; }
}
