using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// This month's budgets, as the dashboard and budgets page ask for them. The made up budget carries over from two
/// years back, so the first call reads all of that, and later ones only this month while the cache keeps the rest.
/// </summary>
public class BudgetBenchmarks
{
    private BenchmarkServices _services = null!;

    /// <summary>
    /// Connects to the seeded database.
    /// </summary>
    [GlobalSetup]
    public void Connect() => _services = BenchmarkServices.FromEnvironment();

    /// <summary>
    /// This month, with every budget's carry-over worked out afresh, as after the user's data changed.
    /// </summary>
    [Benchmark]
    public Task<BudgetMonthOverview> ThisMonth()
    {
        _services.DataVersions.Changed(BenchmarkEnvironment.UserId);

        return ThisMonthAsync();
    }

    /// <summary>
    /// This month again, the finished months' spending from the cache.
    /// </summary>
    [Benchmark]
    public Task<BudgetMonthOverview> ThisMonthCached() => ThisMonthAsync();

    /// <summary>
    /// This month's overview.
    /// </summary>
    private Task<BudgetMonthOverview> ThisMonthAsync()
    {
        DateTime today = DateTime.Today;

        return _services.Budgets.GetMonthAsync(today.Year, today.Month, CancellationToken.None);
    }
}
