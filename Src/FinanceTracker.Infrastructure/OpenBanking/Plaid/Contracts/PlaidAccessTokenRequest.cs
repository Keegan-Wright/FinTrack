namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Names the connection, for the calls that only need its access token.
/// </summary>
public sealed record PlaidAccessTokenRequest
{
    /// <summary>
    /// The connection's access token.
    /// </summary>
    public required string AccessToken { get; init; }
}
