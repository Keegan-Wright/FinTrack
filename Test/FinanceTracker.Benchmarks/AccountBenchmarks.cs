using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Account;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// Accounts with their newest transactions, as the dashboard (1) and the accounts page (10) ask for them.
/// </summary>
public class AccountBenchmarks
{
    private BenchmarkServices _services = null!;

    /// <summary>
    /// How many of each account's newest transactions are read.
    /// </summary>
    [Params(1, 10)]
    public int Newest { get; set; }

    /// <summary>
    /// Connects to the seeded database.
    /// </summary>
    [GlobalSetup]
    public void Connect() => _services = BenchmarkServices.FromEnvironment();

    /// <summary>
    /// Every account and its newest transactions.
    /// </summary>
    [Benchmark]
    public Task<List<AccountAndTransactions>> NewestTransactions() =>
        _services.Accounts.GetAccountsAndMostRecentTransactionsAsync(Newest, CancellationToken.None).ToListAsync()
            .AsTask();
}
