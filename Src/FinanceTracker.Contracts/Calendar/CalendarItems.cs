using System.ComponentModel;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// Everything on one calendar day.
/// </summary>
public class CalendarItems
{
    /// <summary>
    /// The day.
    /// </summary>
    [Description("Date for which the calendar items are being returned")]
    public DateTime Date { get; init; }

    /// <summary>
    /// Transactions that happened on the day.
    /// </summary>
    [Description("List of transactions scheduled for this date")]
    public IEnumerable<CalendarTransactionItem> Transactions { get; init; } = [];

    /// <summary>
    /// Savings goals due on the day.
    /// </summary>
    [Description("List of financial goals relevant to this date")]
    public IEnumerable<CalendarGoalItem> Goals { get; init; } = [];

    /// <summary>
    /// Bills due on the day, paid or not.
    /// </summary>
    [Description("List of bills due on this date and how each stands")]
    public IEnumerable<CalendarBillItem> Bills { get; init; } = [];

    /// <summary>
    /// The user's own events on the day, yearly ones each year.
    /// </summary>
    [Description("List of the user's calendar events on this date")]
    public IEnumerable<CalendarEventItem> Events { get; init; } = [];

    /// <summary>
    /// Debts forecast to be paid off, or the user wants paid off, on the day.
    /// </summary>
    [Description("Debts forecast to be paid off, or the user wants paid off, on this date")]
    public IEnumerable<CalendarDebtItem> Debts { get; init; } = [];

    /// <summary>
    /// Bills whose free trial or contract ends on this day.
    /// </summary>
    [Description("Bills whose free trial or contract ends on this day")]
    public IEnumerable<CalendarBillEndItem> BillEnds { get; init; } = [];

    /// <summary>
    /// Things bought whose last day to return them, or whose warranty, ends on this day.
    /// </summary>
    [Description("Things bought whose last day to return them, or whose warranty, ends on this day")]
    public IEnumerable<CalendarPurchaseItem> PurchaseDates { get; init; } = [];

    /// <summary>
    /// The renewals due on the day.
    /// </summary>
    [Description("Renewals due on the day, e.g. car insurance or a passport")]
    public IEnumerable<CalendarRenewalItem> Renewals { get; init; } = [];
}
