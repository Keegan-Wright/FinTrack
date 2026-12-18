namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks for a link on Plaid's own page, which sends the user back to FinTrack.
/// </summary>
public sealed record PlaidHostedLink
{
    /// <summary>
    /// Where the user is sent back to once they finish, whether or not they connected.
    /// </summary>
    public required string CompletionRedirectUri { get; init; }
}
