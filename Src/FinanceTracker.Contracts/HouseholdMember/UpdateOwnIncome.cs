using System.ComponentModel;

namespace FinanceTracker.Contracts.HouseholdMember;

/// <summary>
/// How the user's own income is worked out, from their pay or as they give it.
/// </summary>
public class UpdateOwnIncome
{
    /// <summary>
    /// Whether their income is filled in from their pay as it's found.
    /// </summary>
    [Description("Whether the user's income is filled in from their pay as it's found")]
    public bool FollowsPay { get; set; }

    /// <summary>
    /// What they take home a month, 0 or more. Used when it doesn't follow their pay.
    /// </summary>
    [Description("Monthly take home income, used when it doesn't follow pay")]
    public decimal MonthlyIncome { get; set; }
}
