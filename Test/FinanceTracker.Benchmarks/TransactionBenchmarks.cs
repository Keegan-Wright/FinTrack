using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// The transactions page's search and one of its filter lists.
/// </summary>
public class TransactionBenchmarks
{
    private BenchmarkServices _services = null!;

    /// <summary>
    /// Connects to the seeded database.
    /// </summary>
    [GlobalSetup]
    public void Connect() => _services = BenchmarkServices.FromEnvironment();

    /// <summary>
    /// The last 30 days, what the page opens on.
    /// </summary>
    [Benchmark(Baseline = true)]
    public Task<List<Transaction>> Last30Days()
    {
        DateTime now = DateTime.UtcNow;

        return Search(new FilterTransactions { FromDate = now.AddDays(-30), ToDate = now });
    }

    /// <summary>
    /// The whole history, as a link with filters or Any time asks for.
    /// </summary>
    [Benchmark]
    public Task<List<Transaction>> Everything() => Search(new FilterTransactions());

    /// <summary>
    /// The tags filter list, every tag in use.
    /// </summary>
    [Benchmark]
    public Task<List<TransactionTagFilter>> TagFilterList() =>
        _services.Transactions.GetTagsForTransactionFiltersAsync(CancellationToken.None).ToListAsync().AsTask();

    private Task<List<Transaction>> Search(FilterTransactions filter) =>
        _services.Transactions.GetAllTransactionsAsync(filter, CancellationToken.None).ToListAsync().AsTask();
}
