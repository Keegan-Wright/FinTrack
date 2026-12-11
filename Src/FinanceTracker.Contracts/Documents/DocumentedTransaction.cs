using System.ComponentModel;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Documents;

/// <summary>
/// A transaction with documents kept with it, or a day to return what was bought by or its warranty's end, for the
/// Documents page.
/// </summary>
public class DocumentedTransaction
{
    /// <summary>
    /// The transaction.
    /// </summary>
    [Description("The transaction")]
    public required Transaction Transaction { get; init; }

    /// <summary>
    /// The documents kept with it, oldest first, empty when it only has dates.
    /// </summary>
    [Description("The documents kept with it, oldest first, empty when it only has dates")]
    public List<Document> Documents { get; init; } = [];
}
