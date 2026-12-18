namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// What a sign in on Plaid's page came to.
/// </summary>
public sealed record PlaidLinkSessionResults
{
    /// <summary>
    /// The banks connected, none when signing in again or when the user gave up.
    /// </summary>
    public List<PlaidItemAddResult> ItemAddResults { get; init; } = [];
}
