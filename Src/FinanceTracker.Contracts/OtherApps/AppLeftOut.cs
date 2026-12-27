using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// Something that can't move between FinTrack and another app, and why.
/// </summary>
public class AppLeftOut
{
    /// <summary>
    /// What it is, e.g. a rule's name.
    /// </summary>
    [Description("What it is, e.g. a rule's name")]
    public required string Name { get; init; }

    /// <summary>
    /// Why it's left out.
    /// </summary>
    [Description("Why it's left out")]
    public required string Reason { get; init; }
}
