namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A connection, from <c>POST /item/get</c>.
/// </summary>
public sealed record PlaidItemDetails
{
    /// <summary>
    /// The connection.
    /// </summary>
    public required PlaidItem Item { get; init; }
}
