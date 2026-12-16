namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// One line of a CSV file.
/// </summary>
/// <param name="Row">Where it is in the file, counted from 1.</param>
/// <param name="Fields">Its fields, trimmed.</param>
internal sealed record CsvLine(int Row, string[] Fields)
{
    /// <summary>
    /// The field in <paramref name="column"/>, empty when the line is shorter or there's no column.
    /// </summary>
    /// <param name="column">The column, counted from 0.</param>
    public string Field(int? column)
    {
        if (column is not { } index || index < 0 || index >= Fields.Length)
        {
            return "";
        }

        return Fields[index];
    }

    /// <summary>
    /// How many columns the line has up to its last that isn't empty, e.g. 8 for a header ending in a comma.
    /// </summary>
    public int Width()
    {
        int width = Fields.Length;

        while (width > 0 && Fields[width - 1].Length == 0)
        {
            width--;
        }

        return width;
    }
}
