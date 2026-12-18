namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A connection's accounts, from <c>POST /accounts/get</c>.
/// </summary>
public sealed record PlaidAccountList
{
    /// <summary>
    /// The accounts.
    /// </summary>
    public List<PlaidAccount> Accounts { get; init; } = [];
}
