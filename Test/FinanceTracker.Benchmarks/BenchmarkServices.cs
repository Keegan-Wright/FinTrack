using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Infrastructure.Health;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// The server's services as the made up user, on the database <see cref="BenchmarkEnvironment"/> hands over.
/// </summary>
public sealed class BenchmarkServices
{
    private BenchmarkServices(BenchmarkContextFactory contexts, CurrentUser user)
    {
        AccountScope accountScope = new(user);
        Accounts = new AccountService(user, contexts, NullLogger<AccountService>.Instance, accountScope);
        Budgets = new BudgetsService(user, contexts, NullLogger<BudgetsService>.Instance, TimeProvider.System);
        Reports = new ReportService(user, contexts, NullLogger<ReportService>.Instance, TimeProvider.System,
            accountScope);
        Transactions = new TransactionsService(user, contexts, NullLogger<TransactionsService>.Instance,
            TimeProvider.System, accountScope);
        NetWorthService netWorth = new(user, contexts, NullLogger<NetWorthService>.Instance, TimeProvider.System,
            accountScope);
        Health = new HealthService(user, contexts, NullLogger<HealthService>.Instance, TimeProvider.System,
            accountScope, Accounts, netWorth);
    }

    /// <summary>
    /// Health figures.
    /// </summary>
    public HealthService Health { get; }

    /// <summary>
    /// Accounts.
    /// </summary>
    public AccountService Accounts { get; }

    /// <summary>
    /// Budgets.
    /// </summary>
    public BudgetsService Budgets { get; }

    /// <summary>
    /// Reports.
    /// </summary>
    public ReportService Reports { get; }

    /// <summary>
    /// Transactions.
    /// </summary>
    public TransactionsService Transactions { get; }

    /// <summary>
    /// The services on the seeded database.
    /// </summary>
    public static BenchmarkServices FromEnvironment()
    {
        CurrentUser user = new();
        user.Set(BenchmarkEnvironment.UserId);
        return new BenchmarkServices(new BenchmarkContextFactory(BenchmarkEnvironment.ConnectionString), user);
    }
}
