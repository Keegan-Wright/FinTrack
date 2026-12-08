using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Calendar;

/// <summary>
/// What was spent each day in the filters' dates, for the calendar heatmap, with the paydays in them and the next one,
/// see <see cref="Services.IReportService.GetSpendingCalendarAsync"/>.
/// </summary>
public class SpendingCalendar
{
    /// <summary>
    /// The first day covered, the filters' start, or else the first transaction's day.
    /// </summary>
    [Description("The first day covered")]
    public DateOnly From { get; init; }

    /// <summary>
    /// The last day covered, the filters' end, or else today.
    /// </summary>
    [Description("The last day covered")]
    public DateOnly To { get; init; }

    /// <summary>
    /// Each day with spending, oldest first. Days without any aren't listed.
    /// </summary>
    [Description("Each day with spending, oldest first, days without any left out")]
    public IList<SpendingDay> Days { get; init; } = [];

    /// <summary>
    /// The paydays from <see cref="From"/> to <see cref="To"/>, empty until the user's pay is picked up.
    /// </summary>
    [Description("The paydays in the days covered, empty until pay is picked up")]
    public IList<DateOnly> Paydays { get; init; } = [];

    /// <summary>
    /// The next payday after today, null until the user's pay is picked up.
    /// </summary>
    [Description("The next payday after today, empty until pay is picked up")]
    public DateOnly? NextPayday { get; init; }

    /// <summary>
    /// Today where the user is, for the countdown to <see cref="NextPayday"/>.
    /// </summary>
    [Description("Today where the user is")]
    public DateOnly Today { get; init; }
}
