using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// How a transaction's note reads on screen.
/// </summary>
public static class NoteText
{
    /// <summary>
    /// <c>Add note</c> when there's none, <c>Edit note</c> when there is.
    /// </summary>
    /// <param name="note">The note now, null for none.</param>
    public static string ActionLabel(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return "Add note";
        }

        return "Edit note";
    }

    /// <summary>
    /// e.g. <c>From your rule Groceries</c>, null when the user wrote it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string? From(Transaction transaction)
    {
        if (transaction.NoteRuleName is not { } ruleName)
        {
            return null;
        }

        return $"From your rule {ruleName}";
    }
}
