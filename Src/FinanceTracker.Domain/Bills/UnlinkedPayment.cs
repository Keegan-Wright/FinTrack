namespace FinanceTracker.Domain.Bills;

/// <summary>
/// Money out to a bill's payee that nothing has linked to a bill, see <see cref="BillEarlierPayments"/>.
/// </summary>
/// <param name="TransactionId">The transaction.</param>
/// <param name="On">The day it was paid, where the user is.</param>
/// <param name="Paid">How much, more than 0.</param>
public sealed record UnlinkedPayment(Guid TransactionId, DateOnly On, decimal Paid);
