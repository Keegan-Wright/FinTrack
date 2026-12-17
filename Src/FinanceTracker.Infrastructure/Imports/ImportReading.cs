using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// What an import file reads as. Its transactions, the lines that can't be read, and for a CSV or QIF file how it
/// was read.
/// </summary>
internal sealed record ImportReading
{
    /// <summary>
    /// Every transaction read, in the file's order.
    /// </summary>
    public required List<ImportRow> Rows { get; init; }

    /// <summary>
    /// Every line that can't be read, in the file's order.
    /// </summary>
    public List<ImportProblem> Problems { get; init; } = [];

    /// <summary>
    /// How a CSV or QIF file was read, null for OFX.
    /// </summary>
    public ImportOptions? Options { get; init; }

    /// <summary>
    /// A CSV's column names.
    /// </summary>
    public List<string> ColumnNames { get; init; } = [];

    /// <summary>
    /// A CSV's first lines as they are.
    /// </summary>
    public List<List<string>> SampleLines { get; init; } = [];

    /// <summary>
    /// How a CSV or QIF file's days could be written, the one used first.
    /// </summary>
    public List<string> DateFormats { get; init; } = [];

    /// <summary>
    /// The ISO currency code the file says it's in, null when it doesn't say, as CSV and QIF never do.
    /// </summary>
    public string? Currency { get; init; }
}
