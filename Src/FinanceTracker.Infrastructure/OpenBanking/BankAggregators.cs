using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <inheritdoc cref="IBankAggregators"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBankAggregators>]
public sealed class BankAggregators : IBankAggregators
{
    private readonly Dictionary<BankAggregator, IBankAggregator> _aggregators;

    /// <param name="aggregators">Every aggregator FinTrack has.</param>
    public BankAggregators(IEnumerable<IBankAggregator> aggregators)
    {
        _aggregators = aggregators.ToDictionary(static x => x.Kind);
    }

    /// <inheritdoc/>
    public IBankAggregator For(BankAggregator kind)
    {
        if (_aggregators.TryGetValue(kind, out IBankAggregator? aggregator))
        {
            return aggregator;
        }

        throw new InvalidOperationException($"There's no aggregator for {kind}.");
    }
}
