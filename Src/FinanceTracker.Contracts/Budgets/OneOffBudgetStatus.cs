using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// How a one-off budget is doing today, or how it went once it's ended.
/// </summary>
public class OneOffBudgetStatus
{
    /// <summary>
    /// The budget's id.
    /// </summary>
    [Description("The budget's id")]
    public Guid BudgetId { get; init; }

    /// <summary>
    /// The budget's name.
    /// </summary>
    [Description("The budget's name")]
    public required string Name { get; init; }

    /// <summary>
    /// Whether all of its tags and accounts have gone, so it covers nothing until it's given one.
    /// </summary>
    [Description("Whether all of the budget's tags and accounts have gone, so it covers nothing")]
    public bool CoversNothing { get; init; }

    /// <summary>
    /// Whether it's upcoming, running or ended.
    /// </summary>
    [Description("Whether the budget is upcoming, running or ended")]
    public OneOffBudgetState State { get; init; }

    /// <summary>
    /// Its first day.
    /// </summary>
    [Description("The budget's first day")]
    public DateOnly StartsOn { get; init; }

    /// <summary>
    /// Its last day.
    /// </summary>
    [Description("The budget's last day, inclusive")]
    public DateOnly EndsOn { get; init; }

    /// <summary>
    /// The first day spending counts, <see cref="StartsOn"/> or earlier.
    /// </summary>
    [Description("The first day spending counts, its first day or earlier")]
    public DateOnly CountsFrom { get; init; }

    /// <summary>
    /// What can be spent over all of it.
    /// </summary>
    [Description("What can be spent over all of it")]
    public decimal Total { get; init; }

    /// <summary>
    /// Money out less refunds, what was paid before and what's pending included, never below 0.
    /// </summary>
    [Description("Money out less refunds, what was paid before it started and what's pending included")]
    public decimal Spent { get; init; }

    /// <summary>
    /// How much of <see cref="Spent"/> was spent before its first day.
    /// </summary>
    [Description("How much of what's spent was spent before its first day")]
    public decimal PaidBefore { get; init; }

    /// <summary>
    /// How much of <see cref="Spent"/> is still pending.
    /// </summary>
    [Description("How much of what's spent is still pending")]
    public decimal Pending { get; init; }

    /// <summary>
    /// What's left, negative when overspent.
    /// </summary>
    [Description("What's left, negative when overspent")]
    public decimal Remaining { get; init; }

    /// <summary>
    /// What spending at a steady pace over its days would have reached by today, on top of what was paid before.
    /// </summary>
    [Description("What spending at a steady pace over its days would have reached by today")]
    public decimal ExpectedByNow { get; init; }

    /// <summary>
    /// Whether spending is no further along than a steady pace would be.
    /// </summary>
    [Description("Whether spending is no further along than a steady pace")]
    public bool OnPace { get; init; }

    /// <summary>
    /// What spending at the pace so far comes to by its last day.
    /// </summary>
    [Description("What spending at the pace so far comes to by its last day")]
    public decimal OnPaceFor { get; init; }

    /// <summary>
    /// Whether the pace so far goes over the total by its last day, while it isn't over yet. Only once a few days in,
    /// so a big spend at the start doesn't count as a pace.
    /// </summary>
    [Description("Whether the pace so far goes over the total by its last day")]
    public bool GoingOver { get; init; }

    /// <summary>
    /// The savings goal it's saved up for in, null for none. Only given to its owner.
    /// </summary>
    [Description("The savings goal it's saved up for in, null for none")]
    public Guid? SavingsGoalId { get; init; }

    /// <summary>
    /// The name of its savings goal, null without one.
    /// </summary>
    [Description("The name of its savings goal, null without one")]
    public string? SavingsGoalName { get; init; }

    /// <summary>
    /// What its savings goal has saved, 0 without one.
    /// </summary>
    [Description("What its savings goal has saved")]
    public decimal Saved { get; init; }

    /// <summary>
    /// What to put in its savings goal each month to have what's left of the total by its first day. 0 once it's
    /// started, all saved or without a goal.
    /// </summary>
    [Description("What to save each month to have what's left of the total by its first day")]
    public decimal SetAsidePerMonth { get; init; }

    /// <summary>
    /// The first and last name of whoever shares it with the user, null when it's their own.
    /// </summary>
    [Description("Who shares the budget with the user, empty when it's their own")]
    public string? SharedBy { get; init; }

    /// <summary>
    /// Whether it's a household budget, see <see cref="Budget.IsHousehold"/>.
    /// </summary>
    [Description("Whether the budget counts spending on every account its owner sees")]
    public bool IsHousehold { get; init; }

    /// <summary>
    /// Whether the user can edit it, see <see cref="Budget.CanChange"/>.
    /// </summary>
    [Description("Whether the user can edit the budget")]
    public bool CanChange { get; init; } = true;
}
