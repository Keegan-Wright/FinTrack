namespace FinanceTracker.Infrastructure.Common.UnusualActivity;

/// <summary>
/// Why a payment is worth a second look.
/// </summary>
public enum UnusualPaymentKind
{
    /// <summary>
    /// The same amount and description on the same account within 2 days of another, which may be one charged twice.
    /// </summary>
    PossibleDuplicate,

    /// <summary>
    /// The bank charging a fee or interest.
    /// </summary>
    BankCharge,

    /// <summary>
    /// A bill the user ended charging again after it ended.
    /// </summary>
    EndedBillCharged
}
