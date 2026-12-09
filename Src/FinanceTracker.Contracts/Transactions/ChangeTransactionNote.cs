using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// The note the user writes on a transaction.
/// </summary>
public class ChangeTransactionNote
{
    /// <summary>
    /// The longest <see cref="Note"/>.
    /// </summary>
    public const int MaxNoteLength = 500;

    /// <summary>
    /// The note, blank to clear it.
    /// </summary>
    [Description("The note, blank to clear it")]
    public string? Note { get; set; }
}
