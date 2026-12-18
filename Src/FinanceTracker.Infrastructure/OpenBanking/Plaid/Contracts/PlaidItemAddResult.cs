namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A bank the user connected in a sign in.
/// </summary>
public sealed record PlaidItemAddResult
{
    /// <summary>
    /// Exchanged for the connection's access token, it lasts 30 minutes.
    /// </summary>
    public required string PublicToken { get; init; }
}
