using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// The user's payday allocation, how it's set up and this payday worked out.
/// </summary>
public class YourPaydayAllocation
{
    /// <summary>
    /// Whether the user has set one up. Nothing else is filled in until they have.
    /// </summary>
    [Description("Whether an allocation is set up")]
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
    /// The lines, in the order they're filled.
    /// </summary>
    [Description("The lines, in the order they're filled")]
    public List<PaydayAllocationLine> Lines { get; init; } = [];

    /// <summary>
    /// This payday worked out, null until one is set up.
    /// </summary>
    [Description("This payday worked out, null until one is set up")]
    public AllocatedPayday? Payday { get; init; }
}
