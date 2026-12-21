using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// This month's budgets, as the dashboard and budgets page ask for them. The made up budget carries over from two
/// years back, so it reads all of that.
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
    /// This month, with every budget's carry-over.
    /// </summary>
    [Benchmark]
    public Task<BudgetMonthOverview> ThisMonth()
    {
        DateTime today = DateTime.Today;

        return _services.Budgets.GetMonthAsync(today.Year, today.Month, CancellationToken.None);
    }
}
