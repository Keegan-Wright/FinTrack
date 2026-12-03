namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// What a <see cref="PaydayAllocation"/> shares out each payday.
/// </summary>
public enum AllocationBasis
{
    /// <summary>
    /// The user's pay, as their pay schedule found it.
    /// </summary>
    Pay = 1,

    /// <summary>
    /// A set amount the user moves into the account each payday.
    /// </summary>
    FixedAmount = 2,

    /// <summary>
    /// Everything paid into the account on payday.
    /// </summary>
    AllMoneyIn = 3
}
