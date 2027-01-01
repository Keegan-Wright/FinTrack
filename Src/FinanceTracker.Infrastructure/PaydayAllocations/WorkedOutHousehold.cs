using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// The household's pay shared out for the current payday, with what it was worked out from.
/// </summary>
/// <param name="Pot">It shared out.</param>
/// <param name="You">The user's own household member, null when they don't pay in.</param>
/// <param name="MoneyIn">What arrived in the shared account during the period.</param>
/// <param name="BillsByAccount">The bills due during the period, by the account they're paid from, those people are
/// paid into included.</param>
internal sealed record WorkedOutHousehold(
    HouseholdPot Pot,
    Guid? You,
    IReadOnlyList<AllocationMoneyIn> MoneyIn,
    IReadOnlyDictionary<Guid, decimal> BillsByAccount);
