using System.Globalization;
using System.IO.Compression;
using CsvHelper;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Writes the CSV files that go to other apps, zipped together. Text a spreadsheet would run as a formula is escaped
/// as in FinTrack's own, as descriptions come from the bank.
/// </summary>
internal static class AppCsv
{
    private static readonly CsvWriterOptions Options = new()
    {
        NewLine = "\r\n",
        Injection = CsvInjection.Escape,
        FormatProvider = CultureInfo.InvariantCulture
    };

    /// <summary>
    /// Adds a CSV to a zip.
    /// </summary>
    /// <param name="zip">The zip.</param>
    /// <param name="name">What the file is called.</param>
    /// <param name="header">Its columns' names.</param>
    /// <param name="lines">Its lines, a decimal written as an amount, a day as ISO and null as nothing.</param>
    public static void Add(ZipArchive zip, string name, string[] header, IEnumerable<object?[]> lines)
    {
        ArgumentNullException.ThrowIfNull(zip);
        ArgumentNullException.ThrowIfNull(lines);

        using Stream entry = zip.CreateEntry(name).Open();
        using CsvWriter writer = CsvWriter.Create(entry, Options, leaveOpen: true);
        writer.WriteHeader(header);

        foreach (object?[] line in lines)
        {
            foreach (object? field in line)
            {
                WriteField(writer, field);
            }

            writer.EndRecord();
        }

        writer.Flush();
    }

    /// <summary>
    /// Makes a zip.
    /// </summary>
    /// <param name="fill">Adds its files.</param>
    public static byte[] Zip(Action<ZipArchive> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);

        using MemoryStream file = new();

        using (ZipArchive zip = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            fill(zip);
        }

        return file.ToArray();
    }

    /// <summary>
    /// Writes one field.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="field">What goes in it.</param>
    private static void WriteField(CsvWriter writer, object? field)
    {
        switch (field)
        {
            case decimal amount:
                writer.WriteField(amount, "0.00");
                break;
            case DateOnly day:
                writer.WriteField(day, "yyyy-MM-dd");
                break;
            case int number:
                writer.WriteField(number, default);
                break;
            default:
                writer.WriteField(field?.ToString() ?? "");
                break;
        }
    }
}
