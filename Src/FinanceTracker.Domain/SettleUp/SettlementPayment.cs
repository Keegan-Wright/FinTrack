namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// A payment between the user and a household member that may settle up what's owed.
/// </summary>
/// <param name="TransactionId">The payment.</param>
/// <param name="Amount">How much, more than 0.</param>
/// <param name="On">The day it was paid.</param>
/// <param name="Description">What the bank called it.</param>
/// <param name="Direction">Which way it went, from the user's side.</param>
public sealed record SettlementPayment(Guid TransactionId, decimal Amount, DateOnly On, string Description,
    SettlementDirection Direction);
