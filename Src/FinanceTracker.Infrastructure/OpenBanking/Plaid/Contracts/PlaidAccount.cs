namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// An account at the bank.
/// </summary>
public sealed record PlaidAccount
{
    /// <summary>
    /// Plaid's id for it, the same for as long as the connection lasts.
    /// </summary>
    public required string AccountId { get; init; }

    /// <summary>
    /// Its name, as the user or the bank calls it.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bank's name for the product.
    /// </summary>
    public string? OfficialName { get; init; }

    /// <summary>
    /// The last digits of its number.
    /// </summary>
    public string? Mask { get; init; }

    /// <summary>
    /// Its kind, e.g. <c>depository</c> or <c>credit</c>.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Its kind within that, e.g. <c>checking</c> or <c>credit card</c>.
    /// </summary>
    public string? Subtype { get; init; }

    /// <summary>
    /// Its balances.
    /// </summary>
    public required PlaidBalances Balances { get; init; }
}
