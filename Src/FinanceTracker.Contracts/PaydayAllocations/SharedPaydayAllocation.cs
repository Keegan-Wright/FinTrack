using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// A payday allocation someone the user is linked with lets them see, as the user pays into it. As FinTrack last worked
/// it out for them, read only.
/// </summary>
public class SharedPaydayAllocation
{
    /// <summary>
    /// Whose it is.
    /// </summary>
    [Description("Whose it is")]
    public string SharedBy { get; init; } = string.Empty;

    /// <summary>
    /// The shared account.
    /// </summary>
    [Description("The shared account's name")]
    public string AccountName { get; init; } = string.Empty;

    /// <summary>
    /// This payday.
    /// </summary>
    [Description("This payday")]
    public AllocatedPayday Payday { get; init; } = new();
}
