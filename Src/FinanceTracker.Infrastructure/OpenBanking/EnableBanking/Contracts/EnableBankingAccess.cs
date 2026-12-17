namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// What a consent covers and how long it lasts.
/// </summary>
public sealed record EnableBankingAccess
{
    /// <summary>
    /// When the consent ends.
    /// </summary>
    public required DateTimeOffset ValidUntil { get; init; }

    /// <summary>
    /// Whether balances can be read, null when not said.
    /// </summary>
    public bool? Balances { get; init; }

    /// <summary>
    /// Whether transactions can be read, null when not said.
    /// </summary>
    public bool? Transactions { get; init; }
}
