using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// The import a transaction came in with, from a file rather than the bank.
/// </summary>
public class TransactionImportedFrom
{
    /// <summary>
    /// The import.
    /// </summary>
    [Description("The import the transaction came in with")]
    public Guid ImportId { get; init; }

    /// <summary>
    /// The name of the file it was imported from.
    /// </summary>
    [Description("Name of the file the transaction was imported from")]
    public string FileName { get; init; } = string.Empty;
}
