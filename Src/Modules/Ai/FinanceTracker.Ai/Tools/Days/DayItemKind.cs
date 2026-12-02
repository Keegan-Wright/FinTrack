namespace FinanceTracker.Ai.Tools.Days;

/// <summary>
/// What happened, or is due, on a day.
/// </summary>
public enum DayItemKind
{
    /// <summary>
    /// A transaction.
    /// </summary>
    Transaction,

    /// <summary>
    /// A bill due.
    /// </summary>
    Bill,

    /// <summary>
    /// An event the user put on their calendar.
    /// </summary>
    Event,

    /// <summary>
    /// The day the user wants to reach a savings goal by.
    /// </summary>
    SavingsGoal,

    /// <summary>
    /// The day a debt is forecast to be paid off, or the user wants it to be.
    /// </summary>
    Debt
}
