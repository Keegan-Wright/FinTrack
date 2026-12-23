namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

/// <summary>
/// A made up result to cache in the tests.
/// </summary>
/// <param name="Spent">An amount.</param>
/// <param name="Label">A name.</param>
public sealed record CachedFigures(decimal Spent, string Label);
