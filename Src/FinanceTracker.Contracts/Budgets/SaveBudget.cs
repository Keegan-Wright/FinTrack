using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// A new budget, or everything about an existing one.
/// </summary>
public class SaveBudget
{
    /// <summary>
    /// The budget's name.
    /// </summary>
    [Description("The budget's name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The user's tags it covers, none for all spending on its <see cref="AccountIds"/>. It needs at least one tag or
    /// account.
    /// </summary>
    [Description("The tags the budget covers, none for all spending on its accounts")]
    public List<Guid> TagIds { get; set; } = [];

    /// <summary>
    /// The accounts it covers, none for every account. Any the user sees, theirs or shared with them, cards included.
    /// </summary>
    [Description("The accounts the budget covers, none for every account")]
    public List<Guid> AccountIds { get; set; } = [];

    /// <summary>
    /// Whether money moved out of its accounts to others counts as spent, for an account the user pays from by moving
    /// money elsewhere first. Moves between its own accounts never count. Only with <see cref="AccountIds"/>.
    /// </summary>
    [Description("Whether money moved out of the budget's accounts to others counts as spent, only with accounts")]
    public bool CountsTransfersOut { get; set; }

    /// <summary>
    /// How much can be spent each month, from the current month on. Not used for a one-off budget.
    /// </summary>
    [Description("How much can be spent each month, from the current month on")]
    public decimal MonthlyLimit { get; set; }

    /// <summary>
    /// What it carries from one month into the next. Not used for a one-off budget.
    /// </summary>
    [Description("What the budget carries from one month into the next")]
    public RolloverMode RolloverMode { get; set; } = RolloverMode.None;

    /// <summary>
    /// Its days and total for a one-off budget, null for a monthly one. A budget stays the kind it was made as.
    /// </summary>
    [Description("The days and total of a one-off budget, null for a monthly one")]
    public OneOffBudget? OneOff { get; set; }

    /// <summary>
    /// The savings goal a one-off budget is saved up for in, null for none. It's aimed at having the total by the first
    /// day. Only its owner can change it, it's left as it is when someone it's shared with saves it.
    /// </summary>
    [Description("The savings goal a one-off budget is saved up for in, null for none")]
    public Guid? SavingsGoalId { get; set; }

    /// <summary>
    /// Whether to make a savings goal named after a one-off budget to save up for it in.
    /// </summary>
    [Description("Whether to make a savings goal named after a one-off budget to save up for it in")]
    public bool CreateSavingsGoal { get; set; }

    /// <summary>
    /// The household member the budget belongs to, null for the household as a whole. Only its owner can change
    /// it, it's left as it is when someone it's shared with saves it.
    /// </summary>
    [Description("The household member the budget belongs to, null for the household as a whole")]
    public Guid? BelongsToHouseholdMemberId { get; set; }
}
