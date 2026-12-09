namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// Which way money went to settle up, from the user's side.
/// </summary>
public enum SettlementDirection
{
    /// <summary>
    /// The other person paid the user.
    /// </summary>
    TheyPaid = 0,

    /// <summary>
    /// The user paid the other person.
    /// </summary>
    YouPaid = 1
}
