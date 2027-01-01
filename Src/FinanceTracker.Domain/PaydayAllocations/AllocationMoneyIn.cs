namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Money that arrived in the shared account, which can tick off someone paying in.
/// </summary>
/// <param name="TransactionId">The transaction.</param>
/// <param name="Amount">How much arrived, more than 0.</param>
/// <param name="On">The day it arrived.</param>
/// <param name="FromAccountId">The account it was matched as a transfer from, null when not known.</param>
/// <param name="FromMemberId">The household member it was matched as coming from, null when not known.</param>
public sealed record AllocationMoneyIn(
    Guid TransactionId,
    decimal Amount,
    DateOnly On,
    Guid? FromAccountId,
    Guid? FromMemberId);
