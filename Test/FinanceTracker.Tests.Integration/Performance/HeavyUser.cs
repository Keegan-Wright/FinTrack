using System.Globalization;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Ui;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// A user with a long, busy history for the session benchmark. <see cref="SeededUser"/>'s something of everything,
/// then <see cref="PerformanceSettings.SessionTransactions"/> transactions over
/// <see cref="PerformanceSettings.SessionYears"/> years on <see cref="PerformanceSettings.SessionAccounts"/>
/// accounts, monthly pay, a tag for each kind of shop, a budget on most tags, a rule for each shop and a balance for
/// every account every day. Made up, the same every run.
/// </summary>
public static class HeavyUser
{
    /// <summary>
    /// A shop whose transactions <see cref="UntaggedTag"/> is never on, to tag them in the session.
    /// </summary>
    public const string TaggedShop = "Coffee House";

    /// <summary>
    /// A tag no transaction has, which the session adds.
    /// </summary>
    public const string UntaggedTag = "Gifts";

    private const string Pay = "Monthly pay";

    /// <summary>
    /// Each shop and the tag its transactions get.
    /// </summary>
    private static readonly (string Shop, string Tag)[] Shops =
    [
        ("Corner Grocer", "Groceries"), ("City Rail", "Transport"), ("Luigi's", "Eating out"),
        ("Burger Barn", "Eating out"), ("Filmflix", "Fun"), ("Garden World", "Home"), ("Book Nook", "Shopping"),
        ("Fuel Stop", "Transport"), ("Pharmacy Plus", "Health"), (TaggedShop, "Eating out"),
        ("Hardware Hut", "Home"), ("Pet Place", "Pets"), ("Toy Town", "Kids"), ("Sun Travel", "Holidays"),
        ("Power Co", "Bills")
    ];

    /// <summary>
    /// The budgets, by tag, with their monthly limit and whether they carry over.
    /// </summary>
    private static readonly (string Tag, decimal Limit, RolloverMode Rollover)[] Budgets =
    [
        ("Groceries", 400m, RolloverMode.CarryBoth), ("Transport", 150m, RolloverMode.None),
        ("Eating out", 200m, RolloverMode.CarryBoth), ("Fun", 60m, RolloverMode.None),
        ("Home", 120m, RolloverMode.CarryBoth), ("Shopping", 150m, RolloverMode.None),
        ("Health", 50m, RolloverMode.CarryBoth), ("Pets", 80m, RolloverMode.None),
        ("Kids", 100m, RolloverMode.CarryBoth), ("Holidays", 250m, RolloverMode.CarryBoth)
    ];

    /// <summary>
    /// Gives <paramref name="username"/>, already in <paramref name="scenario"/>, the history. Dated back from
    /// <paramref name="now"/>, in UTC.
    /// </summary>
    public static async Task SeedAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> contexts)
    {
        await SeededUser.SeedAsync(scenario, username, now);
        List<string> accounts = await AddAccountsAsync(scenario, now);

        foreach (string tag in Shops.Select(x => x.Tag).Append(UntaggedTag).Distinct())
        {
            await scenario.Do(s => s.ClassificationScenario.WithClassification(tag, username, tag));
        }

        int days = PerformanceSettings.SessionYears * 365;
        List<TaggedTransaction>[] histories = Histories(accounts.Count, now, days);

        for (int account = 0; account < accounts.Count; account++)
        {
            // In batches, so one save doesn't hold thousands of encrypted rows
            foreach (TaggedTransaction[] batch in histories[account].Chunk(2_000))
            {
                string name = accounts[account];
                await scenario.Do(s => s.TransactionScenario.WithTaggedTransactions(name, batch));
            }
        }

        DateOnly today = DateOnly.FromDateTime(now);
        await AddBudgetsAsync(scenario, username, today);
        await AddRulesAsync(scenario, username);

        await PerformanceUser.AddBalancesAsync(contexts, scenario.UserMappings[username],
            accounts.Select(x => scenario.AccountMappings[x]).ToList(), today, days);
    }

    /// <summary>
    /// The accounts beyond <see cref="SeededUser"/>'s two, cards and savings in turn. All of them by name, the current
    /// account first.
    /// </summary>
    private static async Task<List<string>> AddAccountsAsync(TestingScenario scenario, DateTime now)
    {
        List<string> accounts = [SeededUser.Current, SeededUser.Savings];

        for (int i = accounts.Count; i < PerformanceSettings.SessionAccounts; i++)
        {
            bool isCard = i % 2 == 0;

            string name = isCard
                ? string.Create(CultureInfo.InvariantCulture, $"Card {i}")
                : string.Create(CultureInfo.InvariantCulture, $"Saver {i}");

            await scenario.Do(s => s.BankAccountScenario.WithAccount(name, "bank", (userId, connectionId) =>
                    new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}",
                        isCard ? "CREDIT_CARD" : "SAVINGS", name, "GBP",
                        isCard ? BankAccountKind.Card : BankAccountKind.Account)))
                .Do(s => s.BankAccountScenario.WithBalance(name, new AccountBalance(900m + i, 900m + i, now)));

            accounts.Add(name);
        }

        return accounts;
    }

    /// <summary>
    /// Each account's transactions. Half are on the current account, the rest spread over the others, and the
    /// current account has pay every month.
    /// </summary>
    private static List<TaggedTransaction>[] Histories(int accountCount, DateTime now, int days)
    {
        Random random = new(26);

        List<TaggedTransaction>[] histories =
            Enumerable.Range(0, accountCount).Select(_ => new List<TaggedTransaction>())
            .ToArray();

        int count = PerformanceSettings.SessionTransactions;

        for (int i = 0; i < count; i++)
        {
            int account = i % 2 == 0 ? 0 : 1 + random.Next(accountCount - 1);
            DateTime occurredAt = now.AddDays(-5 - (i * (double)days / count)).AddMinutes(-random.Next(600));
            histories[account].Add(Spending(random, occurredAt, i));
        }

        for (int month = 0; month < days / 30; month++)
        {
            DateTime paidAt = now.AddMonths(-month - 1);

            TransactionDetails pay = new(string.Create(CultureInfo.InvariantCulture, $"tx-pay-{month}"), Pay,
                TransactionType.Credit, "CREDIT", 2400m, "GBP", paidAt, false, [], TransactionMetadata.None, false);

            histories[0].Add(new TaggedTransaction(pay, null));
        }

        return histories;
    }

    /// <summary>
    /// A payment at a shop, tagged two times in three.
    /// </summary>
    private static TaggedTransaction Spending(Random random, DateTime occurredAt, int index)
    {
        (string shop, string tag) = Shops[random.Next(Shops.Length)];
        decimal amount = Math.Round((decimal)(random.NextDouble() * 120) + 1, 2);
        string description = string.Create(CultureInfo.InvariantCulture, $"{shop} {random.Next(999)}");

        TransactionDetails details = new(string.Create(CultureInfo.InvariantCulture, $"tx-heavy-{index}"),
            description, TransactionType.Debit, "PURCHASE", -amount, "GBP", occurredAt, false, [],
            TransactionMetadata.None, false);

        return new TaggedTransaction(details, random.Next(3) == 0 ? null : tag);
    }

    /// <summary>
    /// A budget on most tags, from two years back.
    /// </summary>
    private static async Task AddBudgetsAsync(TestingScenario scenario, string username, DateOnly today)
    {
        foreach ((string tag, decimal limit, RolloverMode rollover) in Budgets)
        {
            string name = $"{tag} budget";
            Guid tagId = scenario.ClassificationMappings[tag];

            await scenario.Do(s => s.BudgetScenario.WithBudget(name, username, userId => new Budget(userId, name,
                [tagId], [], limit, BudgetMonth.Of(today.AddYears(-2)), rollover)));
        }
    }

    /// <summary>
    /// A rule for each shop, tagging what it sells.
    /// </summary>
    private static async Task AddRulesAsync(TestingScenario scenario, string username)
    {
        for (int order = 0; order < Shops.Length; order++)
        {
            (string shop, string tag) = Shops[order];
            string name = $"Tag {shop}";
            Guid tagId = scenario.ClassificationMappings[tag];
            int ruleOrder = order;

            await scenario.Do(s => s.RuleScenario.WithRule(name, username, userId => new Rule(userId, name,
                ruleOrder, RuleMatchMode.All, [new RuleCondition(RuleField.Description, RuleOperator.Contains, shop)],
                [new RuleAction(RuleActionType.AddTag, tagId)])));
        }
    }
}
