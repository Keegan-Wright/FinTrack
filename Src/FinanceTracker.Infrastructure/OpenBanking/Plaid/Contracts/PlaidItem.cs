namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A connection to a bank, an item in Plaid's terms.
/// </summary>
public sealed record PlaidItem
{
    /// <summary>
    /// Plaid's id for it.
    /// </summary>
    public required string ItemId { get; init; }

    /// <summary>
    /// Plaid's id for the bank.
    /// </summary>
    public string? InstitutionId { get; init; }

    /// <summary>
    /// When the user's consent ends, null when it doesn't.
    /// </summary>
    public DateTimeOffset? ConsentExpirationTime { get; init; }

    /// <summary>
    /// Why it can't be read, null while it can.
    /// </summary>
    public PlaidError? Error { get; init; }
}
