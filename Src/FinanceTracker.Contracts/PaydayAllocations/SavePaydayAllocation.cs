using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// The user's payday allocation, everything about it.
/// </summary>
public class SavePaydayAllocation
{
    /// <summary>
    /// The account the money arrives in, one the user sees.
    /// </summary>
    [Description("The account the money arrives in")]
    public Guid AccountId { get; set; }

    /// <summary>
    /// What's shared out.
    /// </summary>
    [Description("What's shared out each payday")]
    public AllocationBasis Basis { get; set; } = AllocationBasis.Pay;

    /// <summary>
    /// The amount moved in each payday, for <see cref="AllocationBasis.FixedAmount"/>.
    /// </summary>
    [Description("The amount moved in each payday, only for a fixed amount")]
    public decimal? FixedAmount { get; set; }

    /// <summary>
    /// The account the money is moved in from, for <see cref="AllocationBasis.MovedIn"/>.
    /// </summary>
    [Description("The account the money is moved in from, only for money moved in")]
    public Guid? FromAccountId { get; set; }

    /// <summary>
    /// The lines, in the order they're filled.
    /// </summary>
    [Description("The lines, in the order they're filled")]
    public List<PaydayAllocationLine> Lines { get; set; } = [];
}
