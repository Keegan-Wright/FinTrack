using System.Globalization;
using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// The transactions in an OFX file, each <c>STMTTRN</c> in its bank or card statement. An amount is signed from the
/// account holder's side, negative for money going out, for cards as well as accounts. The statement's
/// <c>CURDEF</c> says its currency.
/// </summary>
internal static class OfxImportReader
{
    /// <summary>
    /// Reads the file's transactions.
    /// </summary>
    /// <param name="text">The file's text.</param>
    public static ImportReading Read(string text)
    {
        OfxElement root = OfxTree.Read(text);
        List<ImportRow> rows = [];
        List<ImportProblem> problems = [];
        int line = 0;

        foreach (OfxElement transaction in root.Descendants("STMTTRN"))
        {
            line++;
            string? problem = TryRead(transaction, line, out ImportRow? row);

            if (problem is not null)
            {
                problems.Add(new ImportProblem { Line = line, Reason = problem });
                continue;
            }

            rows.Add(row!);
        }

        string? currency = root.Descendants("CURDEF").FirstOrDefault()?.Value?.Trim();

        if (string.IsNullOrEmpty(currency))
        {
            currency = null;
        }

        return new ImportReading { Rows = rows, Problems = problems, Currency = currency };
    }

    /// <summary>
    /// Reads one transaction.
    /// </summary>
    /// <param name="transaction">Its <c>STMTTRN</c>.</param>
    /// <param name="line">Its number in the file.</param>
    /// <param name="row">The transaction, null when it can't be read.</param>
    /// <returns>Why it can't be read, null when it can.</returns>
    private static string? TryRead(OfxElement transaction, int line, out ImportRow? row)
    {
        row = null;

        if (!TryReadDay(transaction.Field("DTPOSTED"), out DateOnly day))
        {
            return "Its day can't be read";
        }

        if (!ImportAmounts.TryParse(transaction.Field("TRNAMT"), out decimal amount))
        {
            return "Its amount can't be read";
        }

        string? payee = transaction.Field("NAME") ?? transaction.Children.Find(x => x.Name == "PAYEE")?.Field("NAME");
        string? description = ImportDescriptions.Join(payee, transaction.Field("MEMO"));

        if (description is null)
        {
            return "It has no description";
        }

        row = new ImportRow
        {
            Line = line,
            Date = day,
            Description = description,
            Amount = amount,
            Reference = transaction.Field("FITID")
        };

        return null;
    }

    /// <summary>
    /// The day from an OFX date, e.g. <c>20261215</c> or <c>20261215120000.000[-5:EST]</c>, its first eight digits.
    /// </summary>
    /// <param name="value">The date as written.</param>
    /// <param name="day">The day.</param>
    /// <returns>Whether it reads.</returns>
    private static bool TryReadDay(string? value, out DateOnly day)
    {
        day = default;

        if (value is null || value.Length < 8)
        {
            return false;
        }

        return DateOnly.TryParseExact(value[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None,
            out day);
    }
}
