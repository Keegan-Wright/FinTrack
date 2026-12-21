using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// The transactions in a QIF file. Each is a run of lines, one field a line, its kind the first character. <c>D</c>
/// the day, <c>T</c> or <c>U</c> the amount, <c>P</c> the payee, <c>M</c> a memo and <c>N</c> a number, ended by
/// <c>^</c>. Only the transactions under a bank, cash, card or other asset or liability <c>!Type</c> header are read.
/// Investment ones and the account and category lists are skipped. A split's parts are left out, its whole amount
/// counts. Days are written many ways, e.g. <c>25/12/2026</c>, <c>12/25'26</c> or <c>1/ 5'26</c>.
/// </summary>
internal static class QifImportReader
{
    /// <summary>
    /// The <c>!Type</c> headers whose transactions are read.
    /// </summary>
    private static readonly string[] Readable = ["bank", "cash", "ccard", "oth a", "oth l"];

    /// <summary>
    /// Reads the file's transactions.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="options">How its days are written and which way round its amounts are, null to work it out.
    /// </param>
    public static ImportReading Read(string text, ImportOptions? options)
    {
        ArgumentNullException.ThrowIfNull(text);

        List<Dictionary<char, string>> records = Records(text);
        List<string> days = records.Select(static x => x.GetValueOrDefault('D', "")).ToList();
        List<string> dateFormats = ImportDates.FormatsReading(days);
        string? dateFormat = options?.DateFormat ?? dateFormats.FirstOrDefault();
        bool flip = options?.MoneyOutIsPositive ?? false;

        if (dateFormat is not null && !dateFormats.Contains(dateFormat))
        {
            dateFormats.Insert(0, dateFormat);
        }

        List<ImportRow> rows = [];
        List<ImportProblem> problems = [];

        for (int index = 0; index < records.Count; index++)
        {
            int line = index + 1;
            string? problem = TryRead(records[index], line, dateFormat, flip, out ImportRow? row);

            if (problem is not null)
            {
                problems.Add(new ImportProblem { Line = line, Reason = problem });
                continue;
            }

            rows.Add(row!);
        }

        return new ImportReading
        {
            Rows = rows,
            Problems = problems,
            Options = new ImportOptions { DateFormat = dateFormat, MoneyOutIsPositive = flip },
            DateFormats = dateFormats
        };
    }

    /// <summary>
    /// Each transaction's fields by their kind, from the readable sections only, its day written so the usual
    /// formats read it.
    /// </summary>
    /// <param name="text">The file's text.</param>
    private static List<Dictionary<char, string>> Records(string text)
    {
        List<Dictionary<char, string>> records = [];
        Dictionary<char, string> current = [];
        bool reading = false;

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');

            if (line.StartsWith('!'))
            {
                reading = IsReadableHeader(line);
                current = [];
                continue;
            }

            if (!reading || line.Length == 0)
            {
                continue;
            }

            if (line[0] == '^')
            {
                if (current.Count > 0)
                {
                    records.Add(current);
                }

                current = [];
                continue;
            }

            char kind = line[0];
            string value = line[1..].Trim();

            if (kind == 'D')
            {
                value = NormaliseDay(value);
            }

            // The first of each kind, as a split's parts repeat theirs
            current.TryAdd(kind, value);
        }

        if (current.Count > 0)
        {
            records.Add(current);
        }

        return records;
    }

    /// <summary>
    /// Whether a <c>!</c> header starts a section whose transactions are read.
    /// </summary>
    /// <param name="header">The header line.</param>
    private static bool IsReadableHeader(string header)
    {
        if (!header.StartsWith("!Type:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string type = header["!Type:".Length..].Trim();

        return Readable.Any(x => x.Equals(type, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A QIF day written with slashes, e.g. <c>12/25'26</c> and <c>1/ 5'26</c> as <c>12/25/26</c> and <c>1/5/26</c>.
    /// </summary>
    /// <param name="value">The day as written.</param>
    private static string NormaliseDay(string value) =>
        value.Replace('\'', '/').Replace(" ", "", StringComparison.Ordinal);

    /// <summary>
    /// Reads one transaction.
    /// </summary>
    /// <param name="record">Its fields by kind.</param>
    /// <param name="line">Its number in the file.</param>
    /// <param name="dateFormat">How its day is written, null when no format reads the file's days.</param>
    /// <param name="flip">Whether money going out is written as positive.</param>
    /// <param name="row">The transaction, null when it can't be read.</param>
    /// <returns>Why it can't be read, null when it can.</returns>
    private static string? TryRead(Dictionary<char, string> record, int line, string? dateFormat, bool flip,
        out ImportRow? row)
    {
        row = null;

        if (dateFormat is null || !ImportDates.TryParse(record.GetValueOrDefault('D'), dateFormat, out DateOnly day))
        {
            return "Its day can't be read";
        }

        string? amountText = record.GetValueOrDefault('T') ?? record.GetValueOrDefault('U');

        if (!ImportAmounts.TryParse(amountText, out decimal amount))
        {
            return "Its amount can't be read";
        }

        string? description = ImportDescriptions.Join(record.GetValueOrDefault('P'), record.GetValueOrDefault('M'));

        if (description is null)
        {
            return "It has no description";
        }

        if (flip)
        {
            amount = -amount;
        }

        row = new ImportRow
        {
            Line = line,
            Date = day,
            Description = description,
            Amount = amount,
            Reference = record.GetValueOrDefault('N')
        };

        return null;
    }
}
