namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A transaction. Its amount is positive for money going out, as Plaid signs them.
/// </summary>
public sealed record PlaidTransaction
{
    /// <summary>
    /// Plaid's id for it.
    /// </summary>
    public required string TransactionId { get; init; }

    /// <summary>
    /// The account it's on.
    /// </summary>
    public required string AccountId { get; init; }

    /// <summary>
    /// How much, positive for money going out.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    /// Its ISO currency code.
    /// </summary>
    public string? IsoCurrencyCode { get; init; }

    /// <summary>
    /// Its currency's code when it isn't an ISO one.
    /// </summary>
    public string? UnofficialCurrencyCode { get; init; }

    /// <summary>
    /// The day it posted, or happened while pending.
    /// </summary>
    public required DateOnly Date { get; init; }

    /// <summary>
    /// When it happened, null when the bank doesn't say.
    /// </summary>
    public DateTimeOffset? Datetime { get; init; }

    /// <summary>
    /// The bank's description.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The merchant, when Plaid knows it.
    /// </summary>
    public string? MerchantName { get; init; }

    /// <summary>
    /// Whether it hasn't settled yet.
    /// </summary>
    public bool Pending { get; init; }

    /// <summary>
    /// The bank's code for the kind of transaction, e.g. <c>direct debit</c>, mainly from European banks.
    /// </summary>
    public string? TransactionCode { get; init; }

    /// <summary>
    /// Plaid's category for it.
    /// </summary>
    public PlaidPersonalFinanceCategory? PersonalFinanceCategory { get; init; }
}
