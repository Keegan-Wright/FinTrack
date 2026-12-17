namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Tokens an aggregator issued for a connection.
/// </summary>
/// <param name="AccessToken">What its data API is called with.</param>
/// <param name="RefreshToken">What gets the next access token.</param>
/// <param name="ExpiresInSeconds">How long the access token lasts.</param>
public sealed record AggregatorTokens(string AccessToken, string RefreshToken, int ExpiresInSeconds);
