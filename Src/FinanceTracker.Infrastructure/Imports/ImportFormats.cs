using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Works out what kind of import file some text is from its content, not its name, which may be anything.
/// </summary>
internal static class ImportFormats
{
    /// <summary>
    /// How far into the file the OFX markers are looked for.
    /// </summary>
    private const int OfxSniffLength = 4096;

    /// <summary>
    /// OFX when it has an OFX header or root, QIF when it starts with a <c>!</c> header such as <c>!Type:Bank</c>, and
    /// otherwise CSV.
    /// </summary>
    /// <param name="text">The file's text.</param>
    public static ImportFormat Detect(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string start = text.TrimStart();
        string head = start[..Math.Min(start.Length, OfxSniffLength)];

        if (head.StartsWith("OFXHEADER", StringComparison.OrdinalIgnoreCase) ||
            head.Contains("<OFX>", StringComparison.OrdinalIgnoreCase))
        {
            return ImportFormat.Ofx;
        }

        if (start.StartsWith('!'))
        {
            return ImportFormat.Qif;
        }

        return ImportFormat.Csv;
    }
}
