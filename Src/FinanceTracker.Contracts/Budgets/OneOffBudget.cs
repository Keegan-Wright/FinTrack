using System.ComponentModel;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// What makes a budget a one-off, e.g. a trip from 1 to 14 June with £1,500 to spend. Its days are calendar days,
/// whatever the user's pay periods, and both ends count.
/// </summary>
public class OneOffBudget
{
    /// <summary>
    /// Its first day.
    /// </summary>
    [Description("The budget's first day")]
    public DateOnly StartsOn { get; set; }

    /// <summary>
    /// Its last day.
    /// </summary>
    [Description("The budget's last day, inclusive")]
    public DateOnly EndsOn { get; set; }

    /// <summary>
    /// An earlier day spending counts from, e.g. when the flights were booked. Null to count from
    /// <see cref="StartsOn"/>.
    /// </summary>
    [Description("An earlier day spending counts from, null to count from its first day")]
    public DateOnly? CountsFrom { get; set; }

    /// <summary>
    /// What can be spent over all of it.
    /// </summary>
    [Description("What can be spent over all of it")]
    public decimal Total { get; set; }

    /// <summary>
    /// Whether what it counts stays out of monthly budgets, so a trip's meals don't count in an eating out budget too.
    /// </summary>
    [Description("Whether what it counts stays out of monthly budgets")]
    public bool KeepsOutOfMonthly { get; set; }
}
