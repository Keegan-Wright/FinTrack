using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// The transaction already in FinTrack that a row of an import file looks to be.
/// </summary>
public class ImportMatch
{
    /// <summary>
    /// How sure it is.
    /// </summary>
    [Description("How sure it is: ImportedBefore, Same or Possible")]
    public ImportMatchKind Kind { get; init; }

    /// <summary>
    /// The transaction's id.
    /// </summary>
    [Description("The transaction's id")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// The transaction's day.
    /// </summary>
    [Description("The transaction's day")]
    public DateOnly Date { get; init; }

    /// <summary>
    /// The transaction's description.
    /// </summary>
    [Description("The transaction's description")]
    public required string Description { get; init; }
}
