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
    /// The account everything but what the shared account's own bills need moves on to, and the other lines are paid
    /// from, for <see cref="AllocationBasis.HouseholdPay"/>. Null when the lines are paid from the shared account.
    /// </summary>
    [Description("The account the rest moves on to after the shared account, only for the household's pay")]
    public Guid? RestAccountId { get; set; }

    /// <summary>
    /// How the household shares its costs, for <see cref="AllocationBasis.HouseholdPay"/>.
    /// </summary>
    [Description("How the household shares its costs, only for the household's pay")]
    public PotSharing? Sharing { get; set; }

    /// <summary>
    /// Who pays into the shared account, for <see cref="AllocationBasis.HouseholdPay"/>.
    /// </summary>
    [Description("Who pays into the shared account, only for the household's pay")]
    public List<PaydayPayer> Payers { get; set; } = [];

    /// <summary>
    /// Whether the people who pay in and are linked with the user can see it.
    /// </summary>
    [Description("Whether the linked people who pay in can see it")]
    public bool IsShownToPayers { get; set; }

    /// <summary>
    /// The lines, in the order they're filled.
    /// </summary>
    [Description("The lines, in the order they're filled")]
    public List<PaydayAllocationLine> Lines { get; set; } = [];
}
