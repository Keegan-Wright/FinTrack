using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// What ends on a <see cref="CalendarBillEndItem"/>'s day.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CalendarBillEnd>))]
public enum CalendarBillEnd
{
    /// <summary>
    /// Its free trial ends and it starts costing.
    /// </summary>
    TrialEnds = 1,

    /// <summary>
    /// Its contract or deal ends.
    /// </summary>
    ContractEnds = 2
}
