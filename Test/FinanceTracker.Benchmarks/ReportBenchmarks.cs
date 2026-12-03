using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// Spending by tag, as the reports page asks for it.
/// </summary>
public class ReportBenchmarks
{
    private BenchmarkServices _services = null!;

    /// <summary>
    /// Connects to the seeded database.
    /// </summary>
    [GlobalSetup]
    public void Connect() => _services = BenchmarkServices.FromEnvironment();

    /// <summary>
    /// This year so far.
    /// </summary>
    [Benchmark(Baseline = true)]
    public Task<List<SpentInCategoryReport>> ByTagThisYear()
    {
        DateTime now = DateTime.UtcNow;
        FilterTransactions thisYear = new()
        {
            FromDate = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc), ToDate = now
        };
        return ByTag(thisYear);
    }

    /// <summary>
    /// The whole history.
    /// </summary>
    [Benchmark]
    public Task<List<SpentInCategoryReport>> ByTagEverything() => ByTag(new FilterTransactions());

    private Task<List<SpentInCategoryReport>> ByTag(FilterTransactions filter) =>
        _services.Reports.GetCategoryBreakdownReportAsync(filter, CancellationToken.None).ToListAsync().AsTask();
}
