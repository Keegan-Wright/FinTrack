namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// How Plaid reads transactions for a new connection.
/// </summary>
public sealed record PlaidLinkTransactions
{
    /// <summary>
    /// How many days of history Plaid fetches from the bank. It can't be changed once connected.
    /// </summary>
    public required int DaysRequested { get; init; }
}
