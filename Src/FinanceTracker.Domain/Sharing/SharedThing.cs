namespace FinanceTracker.Domain.Sharing;

/// <summary>
/// The kinds of things someone else can change for their owner, through sharing.
/// </summary>
public enum SharedThing
{
    /// <summary>
    /// A transaction, e.g. tagged or split.
    /// </summary>
    Transaction = 0,

    /// <summary>
    /// An account.
    /// </summary>
    Account = 1,

    /// <summary>
    /// A tag.
    /// </summary>
    Tag = 2,

    /// <summary>
    /// A bill.
    /// </summary>
    Bill = 3,

    /// <summary>
    /// A debt.
    /// </summary>
    Debt = 4,

    /// <summary>
    /// A rule.
    /// </summary>
    Rule = 5,

    /// <summary>
    /// A budget.
    /// </summary>
    Budget = 6,

    /// <summary>
    /// A savings goal.
    /// </summary>
    SavingsGoal = 7,

    /// <summary>
    /// A calendar event.
    /// </summary>
    CalendarEvent = 8,

    /// <summary>
    /// A saved view of the transactions page.
    /// </summary>
    SavedView = 9,

    /// <summary>
    /// An asset, e.g. given a new value.
    /// </summary>
    Asset = 10,

    /// <summary>
    /// A renewal, e.g. renewed or given a new date.
    /// </summary>
    Renewal = 11
}
