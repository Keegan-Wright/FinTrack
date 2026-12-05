using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.YearlyCosts;

/// <summary>
/// Where a <see cref="YearlyCost"/> comes from.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<YearlyCostSource>))]
public enum YearlyCostSource
{
    /// <summary>
    /// A bill paid quarterly or yearly.
    /// </summary>
    Bill = 1,

    /// <summary>
    /// A yearly calendar event with an amount to save for it.
    /// </summary>
    Event = 2
}
