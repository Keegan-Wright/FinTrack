namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Why Plaid refused, or why a connection can't be read.
/// </summary>
public sealed record PlaidError
{
    /// <summary>
    /// The kind of error, e.g. <c>ITEM_ERROR</c>.
    /// </summary>
    public string? ErrorType { get; init; }

    /// <summary>
    /// The error, e.g. <c>ITEM_LOGIN_REQUIRED</c>.
    /// </summary>
    public string? ErrorCode { get; init; }

    /// <summary>
    /// What went wrong, for developers.
    /// </summary>
    public string? ErrorMessage { get; init; }
}
