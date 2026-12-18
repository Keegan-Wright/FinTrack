namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// An account's balances. Plaid refreshes them through the day, they may be a few hours old.
/// </summary>
public sealed record PlaidBalances
{
    /// <summary>
    /// What can be spent now, or for a card the credit left. Null when the bank doesn't say.
    /// </summary>
    public decimal? Available { get; init; }

    /// <summary>
    /// The balance, or for a card what's owed as a positive amount.
    /// </summary>
    public decimal? Current { get; init; }

    /// <summary>
    /// A card's credit limit.
    /// </summary>
    public decimal? Limit { get; init; }

    /// <summary>
    /// Its ISO currency code.
    /// </summary>
    public string? IsoCurrencyCode { get; init; }

    /// <summary>
    /// Its currency's code when it isn't an ISO one, as for crypto.
    /// </summary>
    public string? UnofficialCurrencyCode { get; init; }

    /// <summary>
    /// When Plaid last read it, null when it doesn't say.
    /// </summary>
    public DateTimeOffset? LastUpdatedDatetime { get; init; }
}
