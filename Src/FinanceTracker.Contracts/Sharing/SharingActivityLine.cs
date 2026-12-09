using System.ComponentModel;

namespace FinanceTracker.Contracts.Sharing;

/// <summary>
/// What someone the user shares with changed of the user's on a day, e.g. "Sam tagged 3 of your transactions".
/// </summary>
public class SharingActivityLine
{
    /// <summary>
    /// Who changed it.
    /// </summary>
    [Description("Who changed it")]
    public required string Who { get; init; }

    /// <summary>
    /// What they did, starting with what, e.g. "changed 3 of your transactions".
    /// </summary>
    [Description("What they did, e.g. changed 3 of your transactions")]
    public required string What { get; init; }

    /// <summary>
    /// The day they did it.
    /// </summary>
    [Description("The day they did it")]
    public DateOnly On { get; init; }

    /// <summary>
    /// When they last did it that day.
    /// </summary>
    [Description("When they last did it that day")]
    public DateTime LastAt { get; init; }
}
