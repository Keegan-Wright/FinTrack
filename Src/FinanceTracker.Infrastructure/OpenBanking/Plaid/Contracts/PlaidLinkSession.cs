namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A sign in on Plaid's page.
/// </summary>
public sealed record PlaidLinkSession
{
    /// <summary>
    /// When the user finished, null while they haven't.
    /// </summary>
    public DateTimeOffset? FinishedAt { get; init; }

    /// <summary>
    /// What it came to.
    /// </summary>
    public PlaidLinkSessionResults? Results { get; init; }
}
