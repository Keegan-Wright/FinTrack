namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A new connection's access token, from <c>POST /item/public_token/exchange</c>.
/// </summary>
public sealed record PlaidPublicTokenExchange
{
    /// <summary>
    /// What the connection's data is read with. It doesn't expire.
    /// </summary>
    public required string AccessToken { get; init; }

    /// <summary>
    /// Plaid's id for the connection.
    /// </summary>
    public required string ItemId { get; init; }
}
