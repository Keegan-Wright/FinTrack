namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// The money seen moving for one transfer, see <see cref="HouseholdMoneySeen"/>.
/// </summary>
/// <param name="Amount">How much, no more than the transfer needs.</param>
/// <param name="LastTransactionId">The last transaction any came from, null for none.</param>
/// <param name="LastOn">The day of that transaction.</param>
internal sealed record HouseholdMoneyTaken(decimal Amount, Guid? LastTransactionId, DateOnly? LastOn);
