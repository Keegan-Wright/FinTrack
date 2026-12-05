using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// How a bill changed in a review's period.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReviewBillChangeKind>))]
public enum ReviewBillChangeKind
{
    /// <summary>
    /// It started.
    /// </summary>
    Started = 1,

    /// <summary>
    /// Its price changed.
    /// </summary>
    PriceChanged = 2,

    /// <summary>
    /// It ended.
    /// </summary>
    Ended = 3
}
