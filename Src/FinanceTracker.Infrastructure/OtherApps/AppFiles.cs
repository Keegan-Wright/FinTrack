using System.IO.Compression;
using System.Text;
using CsvHelper;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Another app's export as the user sends it, a zip or one CSV, read by the app its content says it's from.
/// </summary>
internal static class AppFiles
{
    /// <summary>
    /// The most a zip's files can come to unzipped, so a small one can't fill the server's memory.
    /// </summary>
    public const long MaxUnzipped = 100 * 1024 * 1024;

    /// <summary>
    /// The most files a zip can have.
    /// </summary>
    private const int MaxFiles = 100;

    private const string TooBigUnzipped = "That zip holds more than 100 MB, which is too much to read.";

    private const string ActualDatabase = "db.sqlite";
    private const string ActualMetadata = "metadata.json";

    /// <summary>
    /// The start of every zip.
    /// </summary>
    private static readonly byte[] ZipHeader = "PK\u0003\u0004"u8.ToArray();

    /// <summary>
    /// Reads an export.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <param name="dateFormat">How its days are written, null to work it out.</param>
    /// <param name="today">Today.</param>
    /// <exception cref="DomainRuleException">It's damaged, or not one FinTrack knows.</exception>
    public static AppData Read(byte[] content, string? dateFormat, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.AsSpan().StartsWith(ZipHeader))
        {
            return ReadTables([ImportText.Decode(content)], dateFormat, today);
        }

        Dictionary<string, byte[]> files = Unzip(content);
        string? database = files.Keys.FirstOrDefault(static x => Path.GetFileName(x) == ActualDatabase);

        if (database is not null)
        {
            string folder = database[..^ActualDatabase.Length];
            string? metadata = null;

            if (files.TryGetValue(folder + ActualMetadata, out byte[]? bytes))
            {
                metadata = Encoding.UTF8.GetString(bytes);
            }

            return ActualReader.Read(files[database], metadata, today);
        }

        return ReadTables(files.Values.Select(ImportText.Decode).ToList(), dateFormat, today);
    }

    /// <summary>
    /// Reads an app's CSV files, whichever of them there are.
    /// </summary>
    /// <param name="texts">The files' text.</param>
    /// <param name="dateFormat">How their days are written, null to work it out.</param>
    /// <param name="today">Today.</param>
    private static AppData ReadTables(List<string> texts, string? dateFormat, DateOnly today)
    {
        List<CsvTable> tables;

        try
        {
            tables = texts.Select(CsvTable.Read).OfType<CsvTable>().ToList();
        }
        catch (CsvFormatException)
        {
            throw new DomainRuleException("That file can't be read. Export it from the other app again.");
        }

        if (tables.Exists(FireflyReader.Knows))
        {
            return FireflyReader.Read(tables, today);
        }

        if (tables.Exists(YnabReader.Knows))
        {
            return YnabReader.Read(tables, dateFormat, today);
        }

        throw new DomainRuleException(
            "That isn't an export FinTrack knows. It reads ones from Actual Budget, Firefly III and YNAB.");
    }

    /// <summary>
    /// The files in a zip that could be an app's, by their path. What macOS adds is left out.
    /// </summary>
    /// <param name="content">The zip.</param>
    private static Dictionary<string, byte[]> Unzip(byte[] content)
    {
        try
        {
            using ZipArchive archive = new(new MemoryStream(content, writable: false), ZipArchiveMode.Read);

            if (archive.Entries.Count > MaxFiles)
            {
                throw new DomainRuleException($"That zip has more than {MaxFiles} files in it.");
            }

            Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
            long left = MaxUnzipped;

            foreach (ZipArchiveEntry entry in archive.Entries.Where(IsWanted))
            {
                byte[] file = ReadEntry(entry, left);
                left -= file.Length;
                files[entry.FullName] = file;
            }

            return files;
        }
        catch (InvalidDataException)
        {
            throw new DomainRuleException("That zip can't be opened. It might be damaged or have a password.");
        }
    }

    /// <summary>
    /// Whether a file in the zip could be part of an export.
    /// </summary>
    /// <param name="entry">The file.</param>
    private static bool IsWanted(ZipArchiveEntry entry)
    {
        if (entry.FullName.StartsWith("__MACOSX", StringComparison.Ordinal))
        {
            return false;
        }

        string extension = Path.GetExtension(entry.Name).ToUpperInvariant();

        return entry.Name is ActualDatabase or ActualMetadata || extension is ".CSV" or ".TSV" or ".TXT";
    }

    /// <summary>
    /// A file's content, counted as it's unzipped, as the size a zip gives can't be trusted.
    /// </summary>
    /// <param name="entry">The file.</param>
    /// <param name="maxSize">The most it can be.</param>
    private static byte[] ReadEntry(ZipArchiveEntry entry, long maxSize)
    {
        using Stream stream = entry.Open();
        using MemoryStream copy = new();
        byte[] chunk = new byte[81920];
        int read;

        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (copy.Length + read > maxSize)
            {
                throw new DomainRuleException(TooBigUnzipped);
            }

            copy.Write(chunk, 0, read);
        }

        return copy.ToArray();
    }
}
