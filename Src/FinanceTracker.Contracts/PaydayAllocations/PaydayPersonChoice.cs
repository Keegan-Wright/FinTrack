using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Someone in the household who can pay into the shared account.
/// </summary>
public class PaydayPersonChoice
{
    /// <summary>
    /// The household member.
    /// </summary>
    [Description("The household member")]
    public Guid MemberId { get; init; }

    /// <summary>
    /// Their name.
    /// </summary>
    [Description("Their name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Whether it's the user themselves.
    /// </summary>
    [Description("Whether it's the user")]
    public bool IsYou { get; init; }

    /// <summary>
    /// What they're paid a month, 0 when not known.
    /// </summary>
    [Description("What they're paid a month, 0 when not known")]
    public decimal Monthly { get; init; }

    /// <summary>
    /// The account their pay was seen arriving in, null when it hasn't been or the user can't see it.
    /// </summary>
    [Description("The account their pay arrives in, null when not known")]
    public Guid? AccountId { get; init; }
}
