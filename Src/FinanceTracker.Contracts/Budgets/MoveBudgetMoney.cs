using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// Money to move from one budget to another in the current month.
/// </summary>
public class MoveBudgetMoney
{
    /// <summary>
    /// The budget it's taken from.
    /// </summary>
    [Description("The budget to take the money from")]
    public Guid FromBudgetId { get; set; }

    /// <summary>
    /// The budget it's given to.
    /// </summary>
    [Description("The budget to give the money to")]
    public Guid ToBudgetId { get; set; }

    /// <summary>
    /// How much, above 0.
    /// </summary>
    [Description("How much to move")]
    public decimal Amount { get; set; }

    /// <summary>
    /// Why, e.g. <c>Food shop ran over</c>, null or empty for none.
    /// </summary>
    [Description("Why the money is moved, optional")]
    public string? Note { get; set; }
}
