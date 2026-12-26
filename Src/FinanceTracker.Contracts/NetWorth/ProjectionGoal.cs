using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// A net worth the user would like to have by an age.
/// </summary>
public class ProjectionGoal
{
    /// <summary>
    /// How much, in today's money.
    /// </summary>
    [Description("How much to have, in today's money")]
    public decimal Amount { get; set; }

    /// <summary>
    /// The age to have it by.
    /// </summary>
    [Description("The age to have it by, from 18 to 100")]
    public int Age { get; set; }

    /// <summary>
    /// Whether the home and its mortgages are left out of what's counted.
    /// </summary>
    [Description("Whether the home and its mortgages are left out of what's counted")]
    public bool LeavesHomeOut { get; set; }
}
