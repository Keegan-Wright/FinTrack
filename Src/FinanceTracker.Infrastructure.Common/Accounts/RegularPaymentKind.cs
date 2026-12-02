namespace FinanceTracker.Infrastructure.Common.Accounts;

/// <summary>
/// What a <see cref="RegularPayment"/> is.
/// </summary>
public enum RegularPaymentKind
{
    /// <summary>
    /// A standing order, for an amount the user set.
    /// </summary>
    StandingOrder,

    /// <summary>
    /// A direct debit, for an amount whoever it pays takes.
    /// </summary>
    DirectDebit
}
