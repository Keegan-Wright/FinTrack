using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Where an allocation line's money goes.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AllocationDestination>))]
public enum AllocationDestination
{
    /// <summary>
    /// It stays in the account the money arrived in.
    /// </summary>
    StaysInAccount = 1,

    /// <summary>
    /// Moved to another of the user's accounts.
    /// </summary>
    Account = 2,

    /// <summary>
    /// Moved somewhere FinTrack doesn't see.
    /// </summary>
    OffFinTrack = 3
}
