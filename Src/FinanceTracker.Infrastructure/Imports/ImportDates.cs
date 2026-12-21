using System.Globalization;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// The days in an import file, in whichever of the usual ways they're written. A file's format is the one that reads
/// every day in it. Where more than one does, e.g. <c>dd/MM/yyyy</c> and <c>MM/dd/yyyy</c> when no day is past the
/// 12th, the app's own culture's way comes first.
/// </summary>
internal static class ImportDates
{
    /// <summary>
    /// The usual ways, day first before month first.
    /// </summary>
    private static readonly string[] Usual =
    [
        "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy", "d/M/yy", "yyyy-MM-dd", "yyyy/MM/dd", "yyyyMMdd", "dd-MM-yyyy",
        "dd.MM.yyyy", "d.M.yyyy", "dd MMM yyyy", "d MMM yyyy", "dd-MMM-yyyy", "d-MMM-yyyy", "dd-MMM-yy", "d MMMM yyyy",
        "MM/dd/yyyy", "M/d/yyyy", "MM/dd/yy", "M/d/yy", "MM-dd-yyyy"
    ];

    /// <summary>
    /// A time that may follow the day, as in a bank's export with times, ignored.
    /// </summary>
    private static readonly string[] Times =
    [
        "", " HH:mm", " HH:mm:ss", " H:mm", " H:mm:ss", "'T'HH:mm:ss", "'T'HH:mm:ssK", "'T'HH:mm:ss.FFFFFFFK"
    ];

    /// <summary>
    /// The formats that read every one of <paramref name="values"/>, empty ones aside, the app culture's first.
    /// None when there are no values.
    /// </summary>
    /// <param name="values">The days as the file writes them.</param>
    public static List<string> FormatsReading(IReadOnlyCollection<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        List<string> written = values.Where(static x => !string.IsNullOrWhiteSpace(x)).ToList();

        if (written.Count == 0)
        {
            return [];
        }

        return Candidates()
            .Where(format => written.TrueForAll(x => TryParse(x, format, out _)))
            .ToList();
    }

    /// <summary>
    /// Whether <paramref name="value"/> reads as a day in any of the usual ways.
    /// </summary>
    /// <param name="value">What might be a day.</param>
    public static bool LooksLikeADay(string value) => Candidates().Any(format => TryParse(value, format, out _));

    /// <summary>
    /// Reads <paramref name="value"/> as a day written as <paramref name="format"/>, with or without a time after it.
    /// </summary>
    /// <param name="value">The day as the file writes it.</param>
    /// <param name="format">How it's written.</param>
    /// <param name="day">The day.</param>
    /// <returns>Whether it reads.</returns>
    public static bool TryParse(string? value, string format, out DateOnly day)
    {
        day = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string[] withTimes = Times.Select(time => format + time).ToArray();

        if (!DateTime.TryParseExact(value.Trim(), withTimes, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out DateTime parsed))
        {
            return false;
        }

        day = DateOnly.FromDateTime(parsed);

        return true;
    }

    /// <summary>
    /// The app culture's short day format, then the usual ones.
    /// </summary>
    private static IEnumerable<string> Candidates() =>
        Usual.Prepend(CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern).Distinct();
}
