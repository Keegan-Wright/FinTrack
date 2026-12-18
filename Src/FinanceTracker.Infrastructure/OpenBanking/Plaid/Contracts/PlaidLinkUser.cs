namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// The user a link is made for.
/// </summary>
public sealed record PlaidLinkUser
{
    /// <summary>
    /// FinTrack's id for them, which Plaid keeps with what they connect.
    /// </summary>
    public required string ClientUserId { get; init; }
}
