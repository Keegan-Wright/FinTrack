namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A new link, from <c>POST /link/token/create</c>.
/// </summary>
public sealed record PlaidLinkToken
{
    /// <summary>
    /// The link token, which finds out how the sign in went.
    /// </summary>
    public required string LinkToken { get; init; }

    /// <summary>
    /// The address of Plaid's page the user signs in on.
    /// </summary>
    public string? HostedLinkUrl { get; init; }
}
