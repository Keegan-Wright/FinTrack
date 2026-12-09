namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// What an entry in a balance between the user and a household member is, from the user's side.
/// </summary>
public enum SettleUpEntryKind
{
    /// <summary>
    /// Part of the user's payment is the member's, so the member owes it.
    /// </summary>
    YouShared = 0,

    /// <summary>
    /// Part of the member's payment is the user's, so the user owes it. Only from a linked user's own splits.
    /// </summary>
    TheyShared = 1,

    /// <summary>
    /// The member paid the user.
    /// </summary>
    TheyPaid = 2,

    /// <summary>
    /// The user paid the member.
    /// </summary>
    YouPaid = 3
}
