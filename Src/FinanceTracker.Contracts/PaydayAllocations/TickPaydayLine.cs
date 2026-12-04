using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Ticks a line of this payday's allocation off, or unticks it.
/// </summary>
public class TickPaydayLine
{
    /// <summary>
    /// Whether its money has moved. False leaves it waiting, and no longer ticked off by what's seen.
    /// </summary>
    [Description("Whether the line's money has moved")]
    public bool IsDone { get; set; }
}
