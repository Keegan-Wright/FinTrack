using System.ComponentModel;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// The last day to return something bought, or its warranty ending, on the calendar.
/// </summary>
public class CalendarPurchaseItem
{
    /// <summary>
    /// The transaction it was bought with.
    /// </summary>
    [Description("The id of the transaction it was bought with")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// The transaction's description, usually where it was bought.
    /// </summary>
    [Description("Description of the transaction it was bought with")]
    public required string Description { get; init; }

    /// <summary>
    /// What was paid, positive.
    /// </summary>
    [Description("What was paid for it")]
    public decimal Paid { get; init; }

    /// <summary>
    /// The day it was bought where the user is.
    /// </summary>
    [Description("The day it was bought")]
    public DateOnly BoughtOn { get; init; }

    /// <summary>
    /// Whether the day is the last to return it or its warranty's end.
    /// </summary>
    [Description("Whether this is the last day to return it or the day its warranty ends")]
    public CalendarPurchaseDate Kind { get; init; }
}
