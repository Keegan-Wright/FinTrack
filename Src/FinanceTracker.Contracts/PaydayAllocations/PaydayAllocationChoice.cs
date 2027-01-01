using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Something a payday allocation can use, an account, budget, savings goal or debt.
/// </summary>
public class PaydayAllocationChoice
{
    /// <summary>
    /// What identifies it.
    /// </summary>
    [Description("What identifies it")]
    public Guid Id { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    [Description("What it's called")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// The account its money goes to, e.g. a goal's savings account or a budget covering one account, null when
    /// there's none.
    /// </summary>
    [Description("The account its money goes to, null when there's none")]
    public Guid? AccountId { get; init; }

    /// <summary>
    /// Whether it's a household budget, whose costs everyone shares.
    /// </summary>
    [Description("Whether it's a household budget")]
    public bool IsHousehold { get; init; }
}
