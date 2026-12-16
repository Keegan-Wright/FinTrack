namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// How sure it is that a row of an import file is a transaction already in FinTrack.
/// </summary>
public enum ImportMatchKind
{
    /// <summary>
    /// The same row came in with an earlier import.
    /// </summary>
    ImportedBefore,

    /// <summary>
    /// A transaction with the same amount, a few days apart at most, with a name like the row's.
    /// </summary>
    Same,

    /// <summary>
    /// A transaction with the same amount, a few days apart at most, but a name not like the row's.
    /// </summary>
    Possible
}
