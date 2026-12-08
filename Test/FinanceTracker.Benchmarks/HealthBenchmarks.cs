using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Health;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// The dashboard's health figures, 18 months read with balances, bills, debts and goals.
/// </summary>
public class HealthBenchmarks
{
    private BenchmarkServices _services = null!;

    /// <summary>
    /// Connects to the seeded database.
    /// </summary>
    [GlobalSetup]
    public void Connect() => _services = BenchmarkServices.FromEnvironment();

    /// <summary>
    /// Every figure, its last 12 months and the pointers.
    /// </summary>
    [Benchmark]
    public Task<HealthFigures> Health() => _services.Health.GetHealthAsync(CancellationToken.None);
}
