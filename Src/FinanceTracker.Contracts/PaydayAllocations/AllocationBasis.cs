using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// What a payday allocation shares out each payday.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AllocationBasis>))]
public enum AllocationBasis
{
    /// <summary>
    /// The user's pay, as their pay schedule found it.
    /// </summary>
    Pay = 1,

    /// <summary>
    /// A set amount the user moves into the account each payday.
    /// </summary>
    FixedAmount = 2,

    /// <summary>
    /// Everything paid into the account on payday.
    /// </summary>
    AllMoneyIn = 3,

    /// <summary>
    /// Money moved into the account from another of the user's accounts this pay period.
    /// </summary>
    MovedIn = 4,

    /// <summary>
    /// The household's pay, each person paying into one shared account the lines are filled from.
    /// </summary>
    HouseholdPay = 5
}
