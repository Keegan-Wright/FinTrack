namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// An amount of money. Enable Banking sends it as a string.
/// </summary>
public sealed record EnableBankingAmount
{
    /// <summary>
    /// Its ISO currency code.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// How much.
    /// </summary>
    public required decimal Amount { get; init; }
}
