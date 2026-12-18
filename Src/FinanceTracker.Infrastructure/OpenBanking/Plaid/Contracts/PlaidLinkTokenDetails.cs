namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// How a link went, from <c>POST /link/token/get</c>.
/// </summary>
public sealed record PlaidLinkTokenDetails
{
    /// <summary>
    /// The sign ins on Plaid's page through it.
    /// </summary>
    public List<PlaidLinkSession> LinkSessions { get; init; } = [];
}
