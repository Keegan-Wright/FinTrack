using System.ComponentModel;

namespace FinanceTracker.Contracts.YearlyCosts;

/// <summary>
/// A cost that comes round less often than monthly, and what to put aside each month to have it by then.
/// </summary>
public class YearlyCost
{
    /// <summary>
    /// Where it comes from.
    /// </summary>
    [Description("Whether it's a bill or a yearly calendar event")]
    public YearlyCostSource Source { get; init; }

    /// <summary>
    /// The bill or calendar event it comes from.
    /// </summary>
    [Description("The bill or calendar event it comes from")]
    public Guid SourceId { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    [Description("What it's called")]
    public required string Name { get; init; }

    /// <summary>
    /// What it next costs.
    /// </summary>
    [Description("What it next costs")]
    public decimal Amount { get; init; }

    /// <summary>
    /// When it's next due.
    /// </summary>
    [Description("When it's next due")]
    public DateOnly NextOn { get; init; }

    /// <summary>
    /// How many times a year it comes round, 4 for quarterly, 1 for yearly.
    /// </summary>
    [Description("How many times a year it comes round")]
    public int TimesAYear { get; init; }

    /// <summary>
    /// The savings goal putting money aside for it, null for none.
    /// </summary>
    [Description("The savings goal putting money aside for it")]
    public Guid? SavingsGoalId { get; init; }

    /// <summary>
    /// Its savings goal's name, null without one.
    /// </summary>
    [Description("Its savings goal's name")]
    public string? SavingsGoalName { get; init; }

    /// <summary>
    /// What its goal has saved, 0 without one.
    /// </summary>
    [Description("What its savings goal has saved")]
    public decimal Saved { get; init; }

    /// <summary>
    /// What to put aside a month to have it by when it's due. What's still needed over the months left.
    /// </summary>
    [Description("What to put aside a month to have it by when it's due")]
    public decimal SetAsidePerMonth { get; init; }

    /// <summary>
    /// Whether the user can choose its savings goal. Only for their own bills and events.
    /// </summary>
    [Description("Whether the user can choose its savings goal")]
    public bool CanChange { get; init; }
}
