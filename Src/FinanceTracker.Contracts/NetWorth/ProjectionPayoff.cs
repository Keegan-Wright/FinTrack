using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// A debt the projection pays off.
/// </summary>
public class ProjectionPayoff
{
    /// <summary>
    /// The debt's name.
    /// </summary>
    [Description("The debt's name")]
    public required string Name { get; init; }

    /// <summary>
    /// The first day of the month it's paid off.
    /// </summary>
    [Description("The first day of the month it's paid off")]
    public DateOnly On { get; init; }
}
