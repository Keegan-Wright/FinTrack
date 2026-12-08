using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Calendar;

/// <summary>
/// One day's spending on the <see cref="SpendingCalendar"/>.
/// </summary>
public class SpendingDay
{
    /// <summary>
    /// The day, where the user is.
    /// </summary>
    [Description("The day")]
    public DateOnly Date { get; init; }

    /// <summary>
    /// What was spent, more than 0.
    /// </summary>
    [Description("What was spent, more than 0")]
    public decimal Spent { get; init; }

    /// <summary>
    /// How many payments it was.
    /// </summary>
    [Description("How many payments it was")]
    public int Payments { get; init; }
}
