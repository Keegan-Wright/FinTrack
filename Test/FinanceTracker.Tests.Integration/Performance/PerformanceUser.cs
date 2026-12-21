
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Ui;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// A user with years of history to measure with. They have <see cref="SeededUser"/>'s something of everything,
/// then <see cref="PerformanceSettings.Transactions"/> more transactions over three years on three accounts, a budget
/// running for two of them with carry-over, and a balance for each account every day. Made up, the same every run.
/// </summary>
public static class PerformanceUser
{
    /// <summary>
    /// How many days the history goes back.
    /// </summary>
    public const int Days = 3 * 365;

    /// <summary>
    /// The card's name.
    /// </summary>
    public const string Card = "Everyday card";

    /// <summary>
    /// The long running budget's name.
    /// </summary>
    public const string LongBudget = "Eating out since forever";

    private static readonly string[] Shops =
    [
        "Corner Grocer", "City Rail", "Luigi's", "Burger Barn", "Filmflix", "Garden World", "Book Nook",
        "Fuel Stop", "Pharmacy Plus", "Coffee House", "Hardware Hut", "Pet Place"
    ];

    private static readonly string[] Tags = ["Groceries", "Transport", "Eating out", "Shopping", "Bills", "Fun"];

    /// <summary>
    /// Gives <paramref name="username"/>, already in <paramref name="scenario"/>, the history. Dated back from
    /// <paramref name="now"/>, in UTC.
    /// </summary>
    public static async Task SeedAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> contexts)
    {
        await SeededUser.SeedAsync(scenario, username, now);

        await scenario.Do(s => s.BankAccountScenario.WithAccount(Card, "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "CREDIT_CARD", Card, "GBP",
                    BankAccountKind.Card)))
            .Do(s => s.BankAccountScenario.WithBalance(Card, new AccountBalance(1200m, -300m, now, 1500m)));

        string[] accounts = [SeededUser.Current, SeededUser.Savings, Card];
        Random random = new(26);
        List<TransactionDetails>[] histories = [[], [], []];

        for (int i = 0; i < PerformanceSettings.Transactions; i++)
        {
            histories[AccountFor(i)].Add(Made(random, now, i));
        }

        for (int account = 0; account < accounts.Length; account++)
        {
            // In batches, so one save doesn't hold thousands of encrypted rows
            foreach (TransactionDetails[] batch in histories[account].Chunk(2_000))
            {
                string name = accounts[account];
                await scenario.Do(s => s.TransactionScenario.WithTransactions(name, batch));
            }
        }

        DateOnly today = DateOnly.FromDateTime(now);

        await scenario.Do(s => s.BudgetScenario.WithBudget(LongBudget, username, userId => new Budget(userId,
            LongBudget, [], [scenario.AccountMappings[Card]], 250m, BudgetMonth.Of(today.AddYears(-2)),
            RolloverMode.CarryBoth)));

        await AddBalancesAsync(contexts, scenario.UserMappings[username],
            accounts.Select(x => scenario.AccountMappings[x]).ToList(), today, Days);
    }

    /// <summary>
    /// Which account the transaction at <paramref name="index"/> is on. 7 in 10 are on the current account, 2 on the
    /// card and 1 on the savings account.
    /// </summary>
    private static int AccountFor(int index)
    {
        int tenth = index % 10;

        if (tenth < 7)
        {
            return 0;
        }

        return tenth < 9 ? 2 : 1;
    }

    /// <summary>
    /// A made up transaction, spread evenly back over <see cref="Days"/>.
    /// </summary>
    private static TransactionDetails Made(Random random, DateTime now, int index)
    {
        DateTime occurredAt = now.AddDays(-5 - (index * (double)Days / PerformanceSettings.Transactions))
            .AddMinutes(-random.Next(600));

        bool isIn = random.Next(12) == 0;
        decimal amount = Math.Round((decimal)(random.NextDouble() * 120) + 1, 2);
        string description = isIn ? "Refund from shop" : $"{Shops[random.Next(Shops.Length)]} {random.Next(999)}";
        List<string> tags = random.Next(3) == 0 ? [] : [Tags[random.Next(Tags.Length)]];

        return new TransactionDetails($"tx-perf-{index}-{random.Next():x}", description,
            isIn ? TransactionType.Credit : TransactionType.Debit, isIn ? "CREDIT" : "PURCHASE",
            isIn ? amount : -amount, "GBP", occurredAt, false, tags, TransactionMetadata.None, false);
    }

    /// <summary>
    /// Every account's balance at the end of each of the last <paramref name="dayCount"/> days, and the net worth
    /// they make, as the nightly snapshot keeps.
    /// </summary>
    public static async Task AddBalancesAsync(IDbContextFactory<FinanceTrackerContext> contexts, Guid user,
        List<Guid> accounts, DateOnly today, int dayCount)
    {
        foreach (DateOnly[] days in Enumerable.Range(0, dayCount).Select(i => today.AddDays(i - dayCount)).Chunk(200))
        {
            await using FinanceTrackerContext context = await contexts.CreateDbContextAsync();

            foreach (DateOnly day in days)
            {
                List<BalanceSnapshot> balances = accounts.ConvertAll(account => Balance(user, account, day));
                context.BalanceSnapshots.AddRange(balances);
                context.NetWorthSnapshots.Add(new NetWorthSnapshot(user, day, balances));
            }

            await context.SaveChangesAsync();
        }
    }

    private static BalanceSnapshot Balance(Guid user, Guid account, DateOnly day)
    {
        decimal amount = 1000m + (day.DayNumber % 97) * 10m;

        return new BalanceSnapshot(user, account, day,
            new AccountBalance(amount, amount, day.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)),
            BalanceSnapshotSource.Synced, isStale: false);
    }
}
