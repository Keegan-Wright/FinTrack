namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// An account's balances, from <c>GET /accounts/{id}/balances</c>.
/// </summary>
public sealed record EnableBankingBalanceList
{
    /// <summary>
    /// The balances.
    /// </summary>
    public List<EnableBankingBalance> Balances { get; init; } = [];
}
