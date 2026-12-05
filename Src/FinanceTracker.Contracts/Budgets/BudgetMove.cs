using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// Money moved from one budget's month to another's, e.g. £30 from fun to food to cover overspending. The limits stay
/// as set, the move is added to one month's available amount and taken from the other's.
/// </summary>
public class BudgetMove
{
    /// <summary>
    /// The move's id, to undo it.
    /// </summary>
    [Description("The move's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// The first day of the month it was moved in, the user's period named after that month.
    /// </summary>
    [Description("The first day of the month the money was moved in")]
    public DateOnly Month { get; init; }

    /// <summary>
    /// The budget it was taken from.
    /// </summary>
    [Description("The budget the money was taken from")]
    public Guid FromBudgetId { get; init; }

    /// <summary>
    /// What the budget it was taken from is called, or <c>Another budget</c> for one the user can't see.
    /// </summary>
    [Description("The name of the budget the money was taken from")]
    public required string FromBudgetName { get; init; }

    /// <summary>
    /// The budget it was given to.
    /// </summary>
    [Description("The budget the money was given to")]
    public Guid ToBudgetId { get; init; }

    /// <summary>
    /// What the budget it was given to is called, or <c>Another budget</c> for one the user can't see.
    /// </summary>
    [Description("The name of the budget the money was given to")]
    public required string ToBudgetName { get; init; }

    /// <summary>
    /// How much, above 0.
    /// </summary>
    [Description("How much was moved")]
    public decimal Amount { get; init; }

    /// <summary>
    /// Why, null when no reason was given.
    /// </summary>
    [Description("Why the money was moved, if a reason was given")]
    public string? Note { get; init; }

    /// <summary>
    /// When it was moved, UTC.
    /// </summary>
    [Description("When the money was moved, UTC")]
    public DateTime MovedAt { get; init; }

    /// <summary>
    /// The first and last name of whoever moved it, null when it was the user.
    /// </summary>
    [Description("Who moved the money, empty when it was the user")]
    public string? MovedBy { get; init; }

    /// <summary>
    /// Whether the user can undo it, in the current month with both budgets theirs to change.
    /// </summary>
    [Description("Whether the user can undo the move")]
    public bool CanUndo { get; init; }
}
