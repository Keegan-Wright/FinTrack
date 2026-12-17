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
    /// Says the file is in another currency than the account, e.g. "This file is in EUR, but Everyday is in GBP. Its
    /// amounts will be taken as GBP, as money isn't converted.".
    /// </summary>
    /// <param name="fileCurrency">The currency the file says it's in.</param>
    /// <param name="accountCurrency">The account's currency.</param>
    /// <param name="accountName">The account's name.</param>
    public static string OtherCurrency(string fileCurrency, string accountCurrency, string accountName) =>
        $"This file is in {fileCurrency}, but {accountName} is in {accountCurrency}. Its amounts will be taken as " +
        $"{accountCurrency}, as money isn't converted.";

    /// <summary>
    /// How many are already in FinTrack and how many are new, e.g. 34 new, 5 already here and 1 possibly here.
    /// </summary>
    /// <param name="preview">What the file reads as.</param>
    public static string Matching(ImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);

        int newCount = preview.RowCount - preview.AlreadyHereCount - preview.PossiblyHereCount;

        if (newCount == preview.RowCount)
        {
            return "All new";
        }

        if (preview.AlreadyHereCount == preview.RowCount)
        {
            return "All already here";
        }

        if (preview.PossiblyHereCount == preview.RowCount)
        {
            return "All possibly here";
        }

        List<string> parts = [];

        if (newCount > 0)
        {
            parts.Add($"{Count(newCount)} new");
        }

        if (preview.AlreadyHereCount > 0)
        {
            parts.Add($"{Count(preview.AlreadyHereCount)} already here");
        }

        if (preview.PossiblyHereCount > 0)
        {
            parts.Add($"{Count(preview.PossiblyHereCount)} possibly here");
        }

        return string.Join(", ", parts[..^1]) + " and " + parts[^1];
    }

    /// <summary>
    /// The import button, e.g. Import 34 transactions.
    /// </summary>
    /// <param name="count">How many it imports.</param>
    public static string ImportButton(int count)
    {
        if (count == 1)
        {
            return "Import 1 transaction";
        }

        return $"Import {Count(count)} transactions";
    }

    /// <summary>
    /// What importing did, e.g. 34 transactions imported, 5 left out as already here.
    /// </summary>
    /// <param name="result">What it did.</param>
    public static string Imported(ImportResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        string added = result.Added == 1 ? "1 transaction imported" : $"{Count(result.Added)} transactions imported";

        if (result.Skipped == 0)
        {
            return added;
        }

        return $"{added}, {Count(result.Skipped)} left out as already here";
    }

    /// <summary>
    /// What a row matched, e.g. Already here as COFFEE SHOP on 3 Dec 2026, or Imported before.
    /// </summary>
    /// <param name="match">What it matched.</param>
    public static string MatchText(ImportMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        if (match.Kind == ImportMatchKind.ImportedBefore)
        {
            return "Imported before";
        }

        string day = match.Date.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

        if (match.Kind == ImportMatchKind.Same)
        {
            return $"Already here as {match.Description} on {day}";
        }

        return $"Possibly here as {match.Description} on {day}";
    }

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
            : $"{Count(preview.RowCount)} transactions";

        return $"{count}, {preview.From:d MMM yyyy} to {preview.To:d MMM yyyy}";
    }

    /// <summary>
    /// A count as the user reads it, e.g. 1,204.
    /// </summary>
    /// <param name="count">The count.</param>
    private static string Count(int count) => count.ToString("N0", CultureInfo.CurrentCulture);
}
