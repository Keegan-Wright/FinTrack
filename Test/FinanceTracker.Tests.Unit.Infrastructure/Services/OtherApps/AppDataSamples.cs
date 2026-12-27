using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.OtherApps;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

/// <summary>
/// A little of everything that can go to another app.
/// </summary>
internal static class AppDataSamples
{
    public static readonly DateOnly Today = new(2026, 12, 26);

    /// <summary>
    /// Two accounts with a wage, a tagged and noted shop, a split and a transfer, two budgets and four rules.
    /// </summary>
    /// <param name="app">The app it's for.</param>
    public static AppData Full(OtherApp app)
    {
        Guid leaving = Guid.NewGuid();
        Guid arriving = Guid.NewGuid();

        AppAccount everyday = new("Everyday")
        {
            Id = Guid.NewGuid(),
            Currency = "GBP",
            StartingBalance = 100m,
            Transactions =
            [
                Transaction(2, "EXAMPLE LTD WAGES", 1500m) with { Tags = ["Pay"] },
                Transaction(3, "EXAMPLE SHOP 123", -12.34m) with
                {
                    Payee = "Example Shop", Tags = ["Groceries", "Big shop"], Note = "for the week"
                },
                Transaction(4, "EXAMPLE MARKET", -30m) with
                {
                    Parts = [new AppPart(-10m, "Groceries", "food"), new AppPart(-20m, "Eating out", null)]
                },
                Transaction(5, "TO SAVINGS", -50m) with
                {
                    Id = leaving, PartnerId = arriving, TransferAccount = "Savings"
                }
            ]
        };

        AppAccount savings = new("Savings")
        {
            Id = Guid.NewGuid(),
            Currency = "GBP",
            StartingBalance = 0m,
            Transactions =
            [
                Transaction(5, "FROM EVERYDAY", 50m) with
                {
                    Id = arriving, PartnerId = leaving, TransferAccount = "Everyday"
                }
            ]
        };

        return new AppData
        {
            App = app,
            Accounts = [everyday, savings],
            Budgets =
            [
                new AppBudget("Groceries", ["Groceries"],
                    [new BudgetLimit(new DateOnly(2026, 11, 1), 200m), new BudgetLimit(new DateOnly(2026, 12, 1), 250m)],
                    RolloverMode.CarryBoth),
                new AppBudget("Going out", ["Eating out", "Cinema"],
                    [new BudgetLimit(new DateOnly(2026, 12, 1), 80m)], RolloverMode.None)
            ],
            Rules =
            [
                new AppRule("Shop", RuleMatchMode.All,
                    [
                        new AppRuleCondition(RuleField.Description, RuleOperator.Contains, "example shop"),
                        new AppRuleCondition(RuleField.Amount, RuleOperator.GreaterThan, "5.00"),
                        new AppRuleCondition(RuleField.Type, RuleOperator.Equals, "Debit")
                    ],
                    [new AppRuleAction(RuleActionType.AddTag, "Groceries")]),
                new AppRule("Wages", RuleMatchMode.All,
                    [
                        new AppRuleCondition(RuleField.Description, RuleOperator.StartsWith, "EXAMPLE LTD"),
                        new AppRuleCondition(RuleField.Account, RuleOperator.Equals, "Everyday")
                    ],
                    [
                        new AppRuleAction(RuleActionType.AddTag, "Pay"),
                        new AppRuleAction(RuleActionType.AddNote, "monthly")
                    ]),
                new AppRule("Either way", RuleMatchMode.All,
                    [new AppRuleCondition(RuleField.Amount, RuleOperator.Between, "10.00", "20.00")],
                    [new AppRuleAction(RuleActionType.AddTag, "Cinema")]),
                new AppRule("Any of two", RuleMatchMode.Any,
                    [
                        new AppRuleCondition(RuleField.Description, RuleOperator.Equals, "CAFE ONE"),
                        new AppRuleCondition(RuleField.Description, RuleOperator.EndsWith, "BISTRO")
                    ],
                    [new AppRuleAction(RuleActionType.AddTag, "Eating out")])
            ]
        };
    }

    private static AppTransaction Transaction(int day, string description, decimal amount) =>
        new(new DateOnly(2026, 11, day), description, amount) { Id = Guid.NewGuid(), Currency = "GBP" };
}
