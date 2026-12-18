namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// A connected bank's consent through one aggregator.
/// </summary>
public sealed record BankAuthorisationSummary
{
    /// <summary>
    /// The aggregator it goes through.
    /// </summary>
    public required OpenBankingAggregator Aggregator { get; init; }

    /// <summary>
    /// When the consent ends, as the aggregator reports it.
    /// </summary>
    public required DateTime ConsentExpiresAt { get; init; }

    /// <summary>
    /// Whether the consent needs renewing, worked out from <see cref="ConsentExpiresAt"/>.
    /// </summary>
    public required ConsentState ConsentState { get; init; }

    /// <summary>
    /// Whether the bank syncs through it. Only one does at a time, the others stand in when its consent ends.
    /// </summary>
    public required bool Syncing { get; init; }
}
