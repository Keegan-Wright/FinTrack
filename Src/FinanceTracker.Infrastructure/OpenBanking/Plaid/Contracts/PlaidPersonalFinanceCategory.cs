namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Plaid's category for a transaction.
/// </summary>
public sealed record PlaidPersonalFinanceCategory
{
    /// <summary>
    /// The broad category, e.g. <c>FOOD_AND_DRINK</c> or <c>TRANSFER_OUT</c>.
    /// </summary>
    public required string Primary { get; init; }

    /// <summary>
    /// The narrower one, e.g. <c>FOOD_AND_DRINK_GROCERIES</c>.
    /// </summary>
    public string? Detailed { get; init; }
}
