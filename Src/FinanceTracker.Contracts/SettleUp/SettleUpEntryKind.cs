namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// What an entry in a balance with someone is, from the user's side.
/// </summary>
public enum SettleUpEntryKind
{
    /// <summary>
    /// Part of the user's payment is theirs, so they owe it.
    /// </summary>
    YouShared = 0,

    /// <summary>
    /// Part of their payment is the user's, so the user owes it.
    /// </summary>
    TheyShared = 1,

    /// <summary>
    /// They paid the user.
    /// </summary>
    TheyPaid = 2,

    /// <summary>
    /// The user paid them.
    /// </summary>
    YouPaid = 3
}
