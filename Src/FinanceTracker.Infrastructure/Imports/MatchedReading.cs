using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// An import file read and its rows matched against the account, ready to preview or import.
/// </summary>
/// <param name="Format">What kind of file it is.</param>
/// <param name="Reading">What it reads as, each row's match set.</param>
/// <param name="RowIds">Each row's id, see <see cref="ImportRowIds"/>.</param>
/// <param name="LooksReversed">Whether its money in and out look the wrong way round.</param>
internal sealed record MatchedReading(ImportFormat Format, ImportReading Reading, List<string> RowIds,
    bool LooksReversed);
