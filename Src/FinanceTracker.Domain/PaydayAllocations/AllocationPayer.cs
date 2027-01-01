namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Someone in the household who pays into the shared account of a <see cref="PaydayAllocation"/>.
/// </summary>
/// <param name="MemberId">The household member, the user's own for themselves.</param>
/// <param name="AccountId">The account they're paid into and pay in from, null when FinTrack doesn't see it.</param>
/// <param name="Kept">What they keep back each payday, for <see cref="PotSharing.KeepSome"/>.</param>
public sealed record AllocationPayer(Guid MemberId, Guid? AccountId, decimal Kept);
