using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// How one budget is doing in one month.
/// </summary>
public class BudgetStatus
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
    /// Whether all of its tags were deleted, so it covers nothing until it's given one.
    /// </summary>
    [Description("Whether all of the budget's tags were deleted, so it covers nothing")]
    public bool CoversNothing { get; init; }

    /// <summary>
    /// That month's limit.
    /// </summary>
    [Description("That month's limit")]
    public decimal Limit { get; init; }

    /// <summary>
    /// Brought from the month before by the rollover mode, negative when overspending was.
    /// </summary>
    [Description("Brought from the month before, negative when overspending was")]
    public decimal CarriedIn { get; init; }

    /// <summary>
    /// Money moved to it this month less money moved from it, negative when more went out, see
    /// <see cref="BudgetMove"/>.
    /// </summary>
    [Description("Money moved to the budget this month less money moved from it")]
    public decimal Moved { get; init; }

    /// <summary>
    /// What can be spent this month, the limit, what was carried in and what was moved.
    /// </summary>
    [Description("What can be spent this month")]
    public decimal Available { get; init; }

    /// <summary>
    /// Money out less refunds, pending included, never below 0.
    /// </summary>
    [Description("Money out less refunds, pending included")]
    public decimal Spent { get; init; }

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
    /// What spending at a steady pace through the month would have reached by today.
    /// </summary>
    [Description("What spending at a steady pace would have reached by today")]
    public decimal ExpectedByNow { get; init; }

    /// <summary>
    /// Whether spending is no further along than a steady pace would be.
    /// </summary>
    [Description("Whether spending is no further along than a steady pace")]
    public bool OnPace { get; init; }

    /// <summary>
    /// What spending at the pace so far comes to by the end of the month.
    /// </summary>
    [Description("What spending at the pace so far comes to by the end of the month")]
    public decimal OnPaceFor { get; init; }

    /// <summary>
    /// Whether the pace so far goes over what's available by the end of the month, while it isn't over yet. Only once
    /// a few days in, so a big spend at the start doesn't count as a pace.
    /// </summary>
    [Description("Whether the pace so far goes over what's available by the end of the month")]
    public bool GoingOver { get; init; }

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
