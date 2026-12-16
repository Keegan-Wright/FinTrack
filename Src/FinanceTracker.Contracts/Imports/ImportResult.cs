using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// What importing a file did.
/// </summary>
public class ImportResult
{
    /// <summary>
    /// The import, to undo it by.
    /// </summary>
    [Description("The import's id, to undo it by")]
    public Guid ImportId { get; init; }

    /// <summary>
    /// How many transactions it brought in.
    /// </summary>
    [Description("How many transactions it brought in")]
    public int Added { get; init; }

    /// <summary>
    /// How many of the file's transactions it left out as already here, or possibly here when those weren't asked
    /// for.
    /// </summary>
    [Description("How many it left out as already here")]
    public int Skipped { get; init; }
}
