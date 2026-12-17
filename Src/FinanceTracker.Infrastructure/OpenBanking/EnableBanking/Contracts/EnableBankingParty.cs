namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// Someone on a transaction.
/// </summary>
public sealed record EnableBankingParty
{
    /// <summary>
    /// Their name.
    /// </summary>
    public string? Name { get; init; }
}
