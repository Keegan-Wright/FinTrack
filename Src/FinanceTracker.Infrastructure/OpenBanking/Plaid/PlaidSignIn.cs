namespace FinanceTracker.Infrastructure.OpenBanking.Plaid;

/// <summary>
/// A sign in on Plaid's page that the user hasn't come back from yet.
/// </summary>
/// <param name="LinkToken">The link's token, which finds out how it went.</param>
/// <param name="AccessToken">The connection being signed in to again, null for a new one.</param>
public sealed record PlaidSignIn(string LinkToken, string? AccessToken);
