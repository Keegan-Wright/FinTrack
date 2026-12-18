namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks for transactions, for <c>POST /transactions/get</c>.
/// </summary>
public sealed record PlaidTransactionsRequest
{
    /// <summary>
    /// The connection's access token.
    /// </summary>
    public required string AccessToken { get; init; }

    /// <summary>
    /// The earliest day.
    /// </summary>
    public required DateOnly StartDate { get; init; }

    /// <summary>
    /// The latest day.
    /// </summary>
    public required DateOnly EndDate { get; init; }

    /// <summary>
    /// Which to give.
    /// </summary>
    public required PlaidTransactionsOptions Options { get; init; }
}
