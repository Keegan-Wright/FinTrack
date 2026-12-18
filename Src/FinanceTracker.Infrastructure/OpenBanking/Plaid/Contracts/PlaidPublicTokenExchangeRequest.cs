namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks for a connection's access token, for <c>POST /item/public_token/exchange</c>.
/// </summary>
public sealed record PlaidPublicTokenExchangeRequest
{
    /// <summary>
    /// The public token a sign in gave.
    /// </summary>
    public required string PublicToken { get; init; }
}
