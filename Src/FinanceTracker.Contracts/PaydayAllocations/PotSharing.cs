using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// How a household shares its costs, which decides how much each person pays into the shared account.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PotSharing>))]
public enum PotSharing
{
    /// <summary>
    /// Each person keeps a set amount and pays in the rest.
    /// </summary>
    KeepSome = 1,

    /// <summary>
    /// What the lines ask is split by what each person is paid, the rest stays with them.
    /// </summary>
    ByIncome = 2,

    /// <summary>
    /// What the lines ask is split evenly, the rest stays with each person.
    /// </summary>
    Evenly = 3
}
