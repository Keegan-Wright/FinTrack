using System.Globalization;
using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Client.Components.Imports;

/// <summary>
/// Words for importing transactions from a file.
/// </summary>
public static class ImportText
{
    /// <summary>
    /// The files that can be picked, by their usual endings.
    /// </summary>
    public const string Accept = ".csv,.ofx,.qfx,.qif,.txt";

    /// <summary>
    /// The kind of file, e.g. CSV.
    /// </summary>
    /// <param name="format">The kind of file.</param>
    public static string FormatName(ImportFormat format) => format switch
    {
        ImportFormat.Ofx => "OFX",
        ImportFormat.Qif => "QIF",
        _ => "CSV"
    };

    /// <summary>
    /// Where a transaction is in the file, e.g. Row 12 in a CSV or Transaction 3 in an OFX or QIF file.
    /// </summary>
    /// <param name="format">The kind of file.</param>
    /// <param name="line">Where it is, counted from 1.</param>
    public static string Where(ImportFormat format, int line)
    {
        if (format == ImportFormat.Csv)
        {
            return $"Row {line}";
        }

        return $"Transaction {line}";
    }

    /// <summary>
    /// A way of writing days, as today would be written, e.g. 15/12/2026 for dd/MM/yyyy.
    /// </summary>
    /// <param name="format">How days are written.</param>
    /// <param name="today">Today.</param>
    public static string DateFormatExample(string format, DateOnly today) =>
        today.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    /// How many transactions and the days they cover, e.g. 1,204 transactions, 3 Jan 2021 to 28 Feb 2024.
    /// </summary>
    /// <param name="preview">What the file reads as.</param>
    public static string Summary(ImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);

        if (preview.RowCount == 0)
        {
            return "No transactions read yet";
        }

        string count = preview.RowCount == 1
            ? "1 transaction"
            : $"{preview.RowCount.ToString("N0", CultureInfo.CurrentCulture)} transactions";

        return $"{count}, {preview.From:d MMM yyyy} to {preview.To:d MMM yyyy}";
    }
}
