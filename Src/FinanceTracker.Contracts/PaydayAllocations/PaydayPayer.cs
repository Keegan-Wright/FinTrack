using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Someone in the household who pays into the shared account, as set up.
/// </summary>
public class PaydayPayer
{
    /// <summary>
    /// The household member, the user's own for themselves.
    /// </summary>
    [Description("The household member")]
    public Guid MemberId { get; set; }

    /// <summary>
    /// The account they're paid into and pay in from, null when FinTrack doesn't see it.
    /// </summary>
    [Description("The account they're paid into, null when FinTrack doesn't see it")]
    public Guid? AccountId { get; set; }

    /// <summary>
    /// What they keep back each payday, for <see cref="PotSharing.KeepSome"/>.
    /// </summary>
    [Description("What they keep back each payday, only when each person keeps some")]
    public decimal Kept { get; set; }
}
