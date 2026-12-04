namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Money that left the account a payday's money arrives in, which can tick off an allocation line.
/// </summary>
/// <param name="TransactionId">The transaction.</param>
/// <param name="Amount">How much left, more than 0.</param>
/// <param name="On">The day it left.</param>
/// <param name="ToAccountId">The user's own account it was matched as a transfer to, null for a payment out.</param>
public sealed record AllocationMoneyOut(Guid TransactionId, decimal Amount, DateOnly On, Guid? ToAccountId);
