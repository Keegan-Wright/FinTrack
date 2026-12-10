using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// What a <see cref="CalendarPurchaseItem"/>'s day is for what was bought.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CalendarPurchaseDate>))]
public enum CalendarPurchaseDate
{
    /// <summary>
    /// The last day to return it.
    /// </summary>
    ReturnBy = 1,

    /// <summary>
    /// The last day of its warranty.
    /// </summary>
    WarrantyEnds = 2
}
