using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// Spending by tag, trends, comparisons, places and the calendar, as the reports page asks for them.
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
    public Task<List<SpentInCategoryReport>> ByTagThisYear() => ByTag(ThisYear());

    /// <summary>
    /// The whole history.
    /// </summary>
    [Benchmark]
    public Task<List<SpentInCategoryReport>> ByTagEverything() => ByTag(new FilterTransactions());

    /// <summary>
    /// Each category this year against its average over the 6 months before each month.
    /// </summary>
    [Benchmark]
    public Task<CategoryTrendsReport> TrendsThisYear() =>
        _services.Reports.GetCategoryTrendsAsync(new TrendCategories { Filters = ThisYear(), AverageMonths = 6 },
            CancellationToken.None);

    /// <summary>
    /// Each category over all the history, every month in it.
    /// </summary>
    [Benchmark]
    public Task<CategoryTrendsReport> TrendsEverything() =>
        _services.Reports.GetCategoryTrendsAsync(new TrendCategories { AverageMonths = 6 }, CancellationToken.None);

    /// <summary>
    /// The last month against the one before, over all the history, as the compare tab opens with no dates.
    /// </summary>
    [Benchmark]
    public Task<CategoryComparison> CompareEverything() =>
        _services.Reports.GetCategoryComparisonAsync(new CompareCategories(), CancellationToken.None);

    /// <summary>
    /// Every place this year, named from each description.
    /// </summary>
    [Benchmark]
    public Task<PlacesReport> PlacesThisYear() =>
        _services.Reports.GetPlacesAsync(ThisYear(), CancellationToken.None);

    /// <summary>
    /// Every place over all the history, as the tab opens with no dates.
    /// </summary>
    [Benchmark]
    public Task<PlacesReport> PlacesEverything() =>
        _services.Reports.GetPlacesAsync(new FilterTransactions(), CancellationToken.None);

    /// <summary>
    /// Each day's spending over all the history, as the calendar tab opens with no dates.
    /// </summary>
    [Benchmark]
    public Task<SpendingCalendar> CalendarEverything() =>
        _services.Reports.GetSpendingCalendarAsync(new FilterTransactions(), CancellationToken.None);

    /// <summary>
    /// From the start of this year to now.
    /// </summary>
    private static FilterTransactions ThisYear()
    {
        DateTime now = DateTime.UtcNow;

        return new FilterTransactions
        {
            FromDate = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc), ToDate = now
        };
    }

    private Task<List<SpentInCategoryReport>> ByTag(FilterTransactions filter) =>
        _services.Reports.GetCategoryBreakdownReportAsync(filter, CancellationToken.None).ToListAsync().AsTask();
}
