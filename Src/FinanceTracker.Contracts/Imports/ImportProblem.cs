using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// A line of an import file that can't be read as a transaction, and why.
/// </summary>
public class ImportProblem
{
    /// <summary>
    /// Where it is in the file, counted from 1.
    /// </summary>
    [Description("Where it is in the file, counted from 1")]
    public int Line { get; init; }

    /// <summary>
    /// Why it can't be read, e.g. that its amount isn't a number.
    /// </summary>
    [Description("Why it can't be read")]
    public required string Reason { get; init; }
}
