using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// The user's payday allocation, how it's set up and this payday worked out.
/// </summary>
public class YourPaydayAllocation
{
    /// <summary>
    /// Whether the user has set one up. Until they have, the rest is a suggestion from their pay, budgets, goals,
    /// debts and bills, to accept or change.
    /// </summary>
    [Description("Whether an allocation is set up, otherwise the rest is a suggestion")]
    public bool IsSetUp { get; init; }

    /// <summary>
    /// The account the money arrives in.
    /// </summary>
    [Description("The account the money arrives in")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// The account's name, empty when it's gone.
    /// </summary>
    [Description("The account's name, empty when it's gone")]
    public string AccountName { get; init; } = string.Empty;

    /// <summary>
    /// Whether the account is gone, disconnected or no longer shared, so another needs choosing.
    /// </summary>
    [Description("Whether the account is gone and another needs choosing")]
    public bool IsAccountMissing { get; init; }

    /// <summary>
    /// What's shared out.
    /// </summary>
    [Description("What's shared out each payday")]
    public AllocationBasis Basis { get; init; } = AllocationBasis.Pay;

    /// <summary>
    /// The amount moved in each payday, for <see cref="AllocationBasis.FixedAmount"/>.
    /// </summary>
    [Description("The amount moved in each payday, only for a fixed amount")]
    public decimal? FixedAmount { get; init; }

    /// <summary>
    /// The account the money is moved in from, for <see cref="AllocationBasis.MovedIn"/>.
    /// </summary>
    [Description("The account the money is moved in from, only for money moved in")]
    public Guid? FromAccountId { get; init; }

    /// <summary>
    /// The account the money is moved in from by name, empty when there's none or it's gone.
    /// </summary>
    [Description("The name of the account the money is moved in from, empty when there's none or it's gone")]
    public string FromAccountName { get; init; } = string.Empty;

    /// <summary>
    /// The account everything but what the shared account's own bills need moves on to, and the other lines are paid
    /// from, for <see cref="AllocationBasis.HouseholdPay"/>. Null when the lines are paid from the shared account.
    /// </summary>
    [Description("The account the rest moves on to after the shared account, only for the household's pay")]
    public Guid? RestAccountId { get; init; }

    /// <summary>
    /// The name of the account the rest moves on to, empty when there's none or it's gone.
    /// </summary>
    [Description("The name of the account the rest moves on to, empty when there's none or it's gone")]
    public string RestAccountName { get; init; } = string.Empty;

    /// <summary>
    /// How the household shares its costs, for <see cref="AllocationBasis.HouseholdPay"/>.
    /// </summary>
    [Description("How the household shares its costs, only for the household's pay")]
    public PotSharing? Sharing { get; init; }

    /// <summary>
    /// Who pays into the shared account, for <see cref="AllocationBasis.HouseholdPay"/>.
    /// </summary>
    [Description("Who pays into the shared account, only for the household's pay")]
    public List<PaydayPayer> Payers { get; init; } = [];

    /// <summary>
    /// Whether the people who pay in and are linked with the user can see it.
    /// </summary>
    [Description("Whether the linked people who pay in can see it")]
    public bool IsShownToPayers { get; init; }

    /// <summary>
    /// The lines, in the order they're filled.
    /// </summary>
    [Description("The lines, in the order they're filled")]
    public List<PaydayAllocationLine> Lines { get; init; } = [];

    /// <summary>
    /// This payday worked out, null when there's no account yet to work it out for.
    /// </summary>
    [Description("This payday worked out, null when there's no account yet")]
    public AllocatedPayday? Payday { get; init; }
}
