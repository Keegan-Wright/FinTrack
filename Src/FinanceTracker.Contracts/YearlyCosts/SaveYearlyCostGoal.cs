using System.ComponentModel;

namespace FinanceTracker.Contracts.YearlyCosts;

/// <summary>
/// The savings goal a yearly bill puts money aside in, an existing one, a new one, or none.
/// </summary>
public class SaveYearlyCostGoal
{
    /// <summary>
    /// The existing goal, null for a new one or none.
    /// </summary>
    [Description("The existing savings goal, null for a new one or none")]
    public Guid? SavingsGoalId { get; set; }

    /// <summary>
    /// Whether to make a new goal named after the bill, aimed at its next payment.
    /// </summary>
    [Description("Whether to make a new savings goal named after the bill")]
    public bool CreateSavingsGoal { get; set; }
}
