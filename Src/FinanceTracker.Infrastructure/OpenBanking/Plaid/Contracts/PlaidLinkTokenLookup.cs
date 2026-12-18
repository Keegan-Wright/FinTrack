namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks how a link went, for <c>POST /link/token/get</c>.
/// </summary>
public sealed record PlaidLinkTokenLookup
{
    /// <summary>
    /// The link token.
    /// </summary>
    public required string LinkToken { get; init; }
}
