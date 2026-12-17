using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Finds the aggregator a connection goes through.
/// </summary>
public interface IBankAggregators
{
    /// <summary>
    /// The aggregator for <paramref name="kind"/>.
    /// </summary>
    /// <param name="kind">Which service.</param>
    /// <exception cref="InvalidOperationException">FinTrack has none for it.</exception>
    IBankAggregator For(BankAggregator kind);
}
