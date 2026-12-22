#if DEBUG
namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// Moves when a connection's consent through one aggregator ends, for the Debug page. Debug builds only.
/// </summary>
public sealed record MoveTestConsentEnd
{
    /// <summary>
    /// The aggregator whose consent moves.
    /// </summary>
    public required OpenBankingAggregator Aggregator { get; init; }

    /// <summary>
    /// When it ends now, in UTC.
    /// </summary>
    public required DateTime ConsentExpiresAt { get; init; }
}
#endif
