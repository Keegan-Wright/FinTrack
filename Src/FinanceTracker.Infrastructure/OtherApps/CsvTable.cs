using System.Globalization;
using CsvHelper;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// A CSV file with named columns, as other apps export them. Separated by commas or, where a comma is the decimal
/// point, tabs or semicolons.
/// </summary>
internal sealed class CsvTable
{
    /// <summary>
    /// The largest line read, guarding against a quote never closed in a large file.
    /// </summary>
    private const int MaxLineSize = 64 * 1024;

    private static readonly CsvReaderOptions ReaderOptions = new()
    {
        HasHeader = false,
        TrimWhitespace = true,
        MaxRecordSize = MaxLineSize,
        IncludeValuesInExceptions = false,
        FormatProvider = CultureInfo.InvariantCulture
    };

    private readonly Dictionary<string, int> _columns = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="lines">Its lines that aren't empty, the header first.</param>
    private CsvTable(List<CsvLine> lines)
    {
        for (int column = 0; column < lines[0].Fields.Length; column++)
        {
            _columns.TryAdd(lines[0].Fields[column], column);
        }

        Lines = lines.Skip(1).ToList();
    }

    /// <summary>
    /// Its lines after the header.
    /// </summary>
    public IReadOnlyList<CsvLine> Lines { get; }

    /// <summary>
    /// Reads a file's text, null when it's empty.
    /// </summary>
    /// <param name="text">The text.</param>
    public static CsvTable? Read(string text)
    {
        List<CsvLine> lines = [];
        using CsvReader reader = CsvReader.Create(new StringReader(text), ReaderOptions, leaveOpen: false);

        while (reader.Read())
        {
            string[] fields = reader.Current.ToArray();

            if (fields.Any(static x => x.Length > 0))
            {
                lines.Add(new CsvLine((int)reader.RowNumber, fields));
            }
        }

        if (lines.Count == 0)
        {
            return null;
        }

        return new CsvTable(lines);
    }

    /// <summary>
    /// Whether it has every one of these columns.
    /// </summary>
    /// <param name="columns">The columns.</param>
    public bool Has(params string[] columns) => columns.All(_columns.ContainsKey);

    /// <summary>
    /// Where a column is, counted from 0.
    /// </summary>
    /// <param name="column">The column's name, one it has.</param>
    public int IndexOf(string column) => _columns[column];

    /// <summary>
    /// A line's text in a column, empty when the table hasn't got it. The <c>'</c> apps put before text a spreadsheet
    /// would run as a formula is taken off.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The column's name.</param>
    public string Get(CsvLine line, string column)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (!_columns.TryGetValue(column, out int index))
        {
            return "";
        }

        string text = line.Field(index);

        if (text.Length > 1 && text[0] == '\'' && text[1] is '=' or '+' or '-' or '@')
        {
            return text[1..];
        }

        return text;
    }

    /// <summary>
    /// A line's text in a column, null when it's empty.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The column's name.</param>
    public string? GetOrNull(CsvLine line, string column)
    {
        string text = Get(line, column);

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text;
    }
}
