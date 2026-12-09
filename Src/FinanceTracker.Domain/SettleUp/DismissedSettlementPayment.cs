using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// A payment to or from a household member the user said wasn't settling up, so it isn't offered again.
/// </summary>
public sealed class DismissedSettlementPayment : AggregateRoot
{
    [Obsolete("EF Use Only")]
    private DismissedSettlementPayment()
    {
    }

    /// <param name="userId">Who dismissed it.</param>
    /// <param name="transactionId">The payment.</param>
    public DismissedSettlementPayment(Guid userId, Guid transactionId) : base(userId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(transactionId, Guid.Empty);
        TransactionId = transactionId;
    }

    /// <summary>
    /// The payment.
    /// </summary>
    public Guid TransactionId { get; private set; }
}
