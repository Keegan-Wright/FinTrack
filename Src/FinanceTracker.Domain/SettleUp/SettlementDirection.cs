namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// Which way money went to settle up, from the side of the user who recorded it.
/// </summary>
public enum SettlementDirection
{
    /// <summary>
    /// The household member paid the user.
    /// </summary>
    TheyPaid = 0,

    /// <summary>
    /// The user paid the household member.
    /// </summary>
    YouPaid = 1
}
