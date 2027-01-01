using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Which step of sharing out the household's pay a transfer is.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PaydayTransferKind>))]
public enum PaydayTransferKind
{
    /// <summary>
    /// Someone paying into the shared account.
    /// </summary>
    PayIn = 1,

    /// <summary>
    /// From the account the lines are paid from to another account.
    /// </summary>
    ToAccount = 2,

    /// <summary>
    /// From the account the lines are paid from to somewhere FinTrack doesn't see.
    /// </summary>
    OffFinTrack = 3,

    /// <summary>
    /// From the shared account to the one the rest moves on to.
    /// </summary>
    MoveOn = 4
}
