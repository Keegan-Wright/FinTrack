using System.ComponentModel;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// A bill's free trial or contract ending, on the calendar.
/// </summary>
public class CalendarBillEndItem
{
    /// <summary>
    /// The bill's id.
    /// </summary>
    [Description("The bill's id")]
    public Guid BillId { get; init; }

    /// <summary>
    /// The bill's name.
    /// </summary>
    [Description("Name of the bill")]
    public required string Name { get; init; }

    /// <summary>
    /// What ends.
    /// </summary>
    [Description("Whether its free trial or its contract ends")]
    public CalendarBillEnd Kind { get; init; }
}
