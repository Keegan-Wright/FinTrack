using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// Says who in the household a transaction belongs to.
/// </summary>
public class ChangeTransactionBelonging
{
    /// <summary>
    /// The household member it belongs to, null for the household as a whole.
    /// </summary>
    [Description("The household member the transaction belongs to, null for the household as a whole")]
    public Guid? BelongsToHouseholdMemberId { get; set; }
}
