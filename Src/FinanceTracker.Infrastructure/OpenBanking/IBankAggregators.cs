using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Finds the aggregator a connection goes through.
/// </summary>
public interface IBankAggregators
{
    /// <summary>
    /// The aggregators whose settings are filled in, the only ones banks can be connected and synced through.
    /// </summary>
    IReadOnlyList<BankAggregator> Configured { get; }

    /// <summary>
    /// The aggregator for <paramref name="kind"/>.
    /// </summary>
    /// <param name="kind">Which service.</param>
    /// <exception cref="InvalidOperationException">FinTrack has none for it, or it isn't set up.</exception>
    IBankAggregator For(BankAggregator kind);
}
