using System.Globalization;
using CsvHelper;
using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// The transactions in a CSV file, by its columns as given or as guessed, see <see cref="CsvColumnGuess"/>. Lines
/// before the header with fewer columns than the rest, e.g. an account name or a date range, are skipped. Columns
/// empty on every line, e.g. after a header ending in a comma, are left out.
/// </summary>
internal static class CsvImportReader
{
    /// <summary>
    /// How many lines <see cref="ImportReading.SampleLines"/> holds, the header and five more when there is one.
    /// </summary>
    private const int SampleLineCount = 6;

    /// <summary>
    /// The largest line read, guarding against a quote never closed in a large file.
    /// </summary>
    private const int MaxLineSize = 64 * 1024;

    /// <summary>
    /// Statuses saying a transaction didn't go through.
    /// </summary>
    private static readonly HashSet<string> DidntGoThrough =
        new(["reverted", "declined", "failed", "cancelled", "canceled", "refused", "rejected"], StringComparer.Ordinal);

    private static readonly CsvReaderOptions ReaderOptions = new()
    {
        HasHeader = false,
        TrimWhitespace = true,
        MaxRecordSize = MaxLineSize,
        IncludeValuesInExceptions = false,
        FormatProvider = CultureInfo.InvariantCulture
    };

    /// <summary>
    /// Reads the file's transactions.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="options">Which columns hold what, null to guess them.</param>
    public static ImportReading Read(string text, ImportOptions? options)
    {
        List<CsvLine> lines = Lines(text);

        if (lines.Count == 0)
        {
            return new ImportReading { Rows = [] };
        }

        int columnCount = lines.Max(static x => x.Width());
        ImportOptions columns = options ?? CsvColumnGuess.Guess(lines);
        List<CsvLine> data = lines.Skip(columns.HasHeader ? 1 : 0).ToList();

        List<string> dateFormats = ImportDates.FormatsReading(data.Select(x => x.Field(columns.Date)).ToList());
        string? dateFormat = columns.DateFormat ?? dateFormats.FirstOrDefault();

        if (dateFormat is not null && !dateFormats.Contains(dateFormat))
        {
            dateFormats.Insert(0, dateFormat);
        }

        ImportOptions read = WithDateFormat(columns, dateFormat);
        List<ImportRow> rows = [];
        List<ImportProblem> problems = [];

        if (CanRead(read, columnCount))
        {
            foreach (CsvLine line in data)
            {
                string? problem = TryRead(line, read, out ImportRow? row);

                if (problem is not null)
                {
                    problems.Add(new ImportProblem { Line = line.Row, Reason = problem });
                    continue;
                }

                rows.Add(row!);
            }
        }

        return new ImportReading
        {
            Rows = rows,
            Problems = problems,
            Options = read,
            ColumnNames = ColumnNames(lines[0], columnCount, read.HasHeader),
            SampleLines = lines.Take(SampleLineCount).Select(x => Padded(x, columnCount)).ToList(),
            DateFormats = dateFormats
        };
    }

    /// <summary>
    /// The file's lines that aren't empty, from the first with as many columns as most of them have, or more, as a
    /// header ending in a comma has.
    /// </summary>
    /// <param name="text">The file's text.</param>
    private static List<CsvLine> Lines(string text)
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
            return lines;
        }

        int usualCount = lines.GroupBy(static x => x.Fields.Length)
            .MaxBy(static x => x.Count())!
            .Key;

        int first = lines.FindIndex(x => x.Fields.Length >= usualCount);

        return lines.Skip(first).ToList();
    }

    /// <summary>
    /// Whether the columns are enough to read a transaction. A day, a description and an amount, or money in or out,
    /// each one the file has.
    /// </summary>
    /// <param name="options">The columns.</param>
    /// <param name="columnCount">How many columns the file has.</param>
    private static bool CanRead(ImportOptions options, int columnCount)
    {
        bool hasAmount = Within(options.Amount, columnCount) || Within(options.MoneyIn, columnCount) ||
                         Within(options.MoneyOut, columnCount);

        return options.DateFormat is not null && Within(options.Date, columnCount) &&
               Within(options.Description, columnCount) && hasAmount;
    }

    /// <summary>
    /// Whether <paramref name="column"/> is one of the file's.
    /// </summary>
    /// <param name="column">The column, counted from 0, null when there's none.</param>
    /// <param name="columnCount">How many columns the file has.</param>
    private static bool Within(int? column, int columnCount) => column >= 0 && column < columnCount;

    /// <summary>
    /// Reads one line.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="options">Its columns, with how its days are written.</param>
    /// <param name="row">The transaction, null when it can't be read.</param>
    /// <returns>Why it can't be read, null when it can.</returns>
    private static string? TryRead(CsvLine line, ImportOptions options, out ImportRow? row)
    {
        row = null;

        if (!ImportDates.TryParse(line.Field(options.Date), options.DateFormat!, out DateOnly day))
        {
            return "Its day can't be read";
        }

        string? statusProblem = StatusProblem(line.Field(options.Status));

        if (statusProblem is not null)
        {
            return statusProblem;
        }

        string? amountProblem = TryReadAmount(line, options, out decimal amount);

        if (amountProblem is not null)
        {
            return amountProblem;
        }

        string description = line.Field(options.Description);

        if (description.Length == 0)
        {
            return "It has no description";
        }

        string reference = line.Field(options.Reference);

        row = new ImportRow
        {
            Line = line.Row,
            Date = day,
            Description = description,
            Amount = amount,
            Reference = reference.Length > 0 ? reference : null
        };

        return null;
    }

    /// <summary>
    /// Why a line is left out by its status, when it's still pending or didn't go through, e.g. Revolut's
    /// <c>PENDING</c>, <c>REVERTED</c> or <c>DECLINED</c>. Null for any other status, or none.
    /// </summary>
    /// <param name="status">The line's status.</param>
    private static string? StatusProblem(string status)
    {
        if (status.Length == 0)
        {
            return null;
        }

        string word = status.Trim().ToLowerInvariant();

        if (word == "pending")
        {
            return "It's still pending";
        }

        if (DidntGoThrough.Contains(word))
        {
            return "It didn't go through";
        }

        return null;
    }

    /// <summary>
    /// Reads a line's amount, from its amount column, or from money in less money out.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="options">Its columns.</param>
    /// <param name="amount">The amount, negative for money going out.</param>
    /// <returns>Why it can't be read, null when it can.</returns>
    private static string? TryReadAmount(CsvLine line, ImportOptions options, out decimal amount)
    {
        amount = 0;

        if (options.Amount is not null)
        {
            if (!ImportAmounts.TryParse(line.Field(options.Amount), out amount))
            {
                return "Its amount can't be read";
            }

            if (options.MoneyOutIsPositive)
            {
                amount = -amount;
            }

            return null;
        }

        string moneyIn = line.Field(options.MoneyIn);
        string moneyOut = line.Field(options.MoneyOut);

        if (moneyIn.Length == 0 && moneyOut.Length == 0)
        {
            return "It has no amount";
        }

        decimal paidIn = 0;
        decimal paidOut = 0;

        if (moneyIn.Length > 0 && !ImportAmounts.TryParse(moneyIn, out paidIn))
        {
            return "Its money in can't be read";
        }

        if (moneyOut.Length > 0 && !ImportAmounts.TryParse(moneyOut, out paidOut))
        {
            return "Its money out can't be read";
        }

        amount = Math.Abs(paidIn) - Math.Abs(paidOut);

        return null;
    }

    /// <summary>
    /// The columns' names, from the header when there is one, Column 1, Column 2 and so on where there isn't.
    /// </summary>
    /// <param name="first">The file's first line.</param>
    /// <param name="columnCount">How many columns the file has.</param>
    /// <param name="hasHeader">Whether the first line is the header.</param>
    private static List<string> ColumnNames(CsvLine first, int columnCount, bool hasHeader)
    {
        List<string> names = [];

        for (int column = 0; column < columnCount; column++)
        {
            string name = "";

            if (hasHeader)
            {
                name = first.Field(column);
            }

            if (name.Length == 0)
            {
                name = $"Column {column + 1}";
            }

            names.Add(name);
        }

        return names;
    }

    /// <summary>
    /// A line's fields, with empty ones added to make up <paramref name="columnCount"/>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="columnCount">How many columns the file has.</param>
    private static List<string> Padded(CsvLine line, int columnCount) =>
        Enumerable.Range(0, columnCount).Select(x => line.Field(x)).ToList();

    /// <summary>
    /// A copy of <paramref name="options"/> with how its days are written.
    /// </summary>
    /// <param name="options">The columns.</param>
    /// <param name="dateFormat">How the days are written, null when nothing reads them.</param>
    private static ImportOptions WithDateFormat(ImportOptions options, string? dateFormat) => new()
    {
        HasHeader = options.HasHeader,
        Date = options.Date,
        Description = options.Description,
        Amount = options.Amount,
        MoneyIn = options.MoneyIn,
        MoneyOut = options.MoneyOut,
        Reference = options.Reference,
        Status = options.Status,
        DateFormat = dateFormat,
        MoneyOutIsPositive = options.MoneyOutIsPositive
    };
}
