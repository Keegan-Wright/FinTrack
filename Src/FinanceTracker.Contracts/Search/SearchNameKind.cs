namespace FinanceTracker.Contracts.Search;

/// <summary>
/// The kinds of thing search finds by name.
/// </summary>
public enum SearchNameKind
{
    /// <summary>
    /// A bank account, the user's own or one shared with them.
    /// </summary>
    Account = 0,

    /// <summary>
    /// A tag.
    /// </summary>
    Tag = 1,

    /// <summary>
    /// A budget.
    /// </summary>
    Budget = 2,

    /// <summary>
    /// A savings goal.
    /// </summary>
    SavingsGoal = 3,

    /// <summary>
    /// A bill.
    /// </summary>
    Bill = 4,

    /// <summary>
    /// A debt.
    /// </summary>
    Debt = 5,

    /// <summary>
    /// A household member.
    /// </summary>
    HouseholdMember = 6,

    /// <summary>
    /// A rule.
    /// </summary>
    Rule = 7,

    /// <summary>
    /// A saved view of the transactions page.
    /// </summary>
    SavedView = 8,

    /// <summary>
    /// An asset, e.g. a home or a pension.
    /// </summary>
    Asset = 9,

    /// <summary>
    /// A document kept with a transaction, by its file name.
    /// </summary>
    Document = 10
}
