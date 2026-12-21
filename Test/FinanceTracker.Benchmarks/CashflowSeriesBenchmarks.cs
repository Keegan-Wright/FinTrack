using BenchmarkDotNet.Attributes;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// The dashboard's cash flow chart's points, built in the browser from the transactions.
/// </summary>
public class CashflowSeriesBenchmarks
{
    private List<Transaction> _transactions = null!;

    private DateTime _from;

    private DateTime _monthStart;

    private DateTime _to;

    /// <summary>
    /// Reads the whole history once.
    /// </summary>
    [GlobalSetup]
    public async Task LoadTransactionsAsync()
    {
        BenchmarkServices services = BenchmarkServices.FromEnvironment();

        _transactions = await services.Transactions
            .GetAllTransactionsAsync(new FilterTransactions(), CancellationToken.None).ToListAsync();

        _to = DateTime.Now;
        _monthStart = new DateTime(_to.Year, _to.Month, 1, 0, 0, 0, DateTimeKind.Local);
        _from = _transactions.Min(x => x.TransactionTime).ToLocalTime();
    }

    /// <summary>
    /// This month, a point a day, as the dashboard opens on. Every transaction is still looked at.
    /// </summary>
    [Benchmark(Baseline = true)]
    public List<CashflowPoint> ThisMonth() => CashflowSeries.Build(_transactions, _monthStart, _to);

    /// <summary>
    /// The whole history, a point a month.
    /// </summary>
    [Benchmark]
    public List<CashflowPoint> Everything() => CashflowSeries.Build(_transactions, _from, _to);
}
