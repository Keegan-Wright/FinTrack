using System.Text.RegularExpressions;
using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Guesses which of a CSV's columns hold what. From the header's names when the first line has no day in it, e.g.
/// <c>Date</c>, <c>Description</c> and <c>Amount</c>, or <c>Paid in (£)</c> and <c>Paid out (£)</c>. What the names
/// don't settle, or everything without a header, from what the columns hold. The first that's all days, the first
/// other that's all amounts, and the one with the longest text as the description. An amount column with gaps that
/// another fills, e.g. Debit and Credit, is taken as money out then money in, as UK banks usually order them.
/// </summary>
internal static partial class CsvColumnGuess
{
    /// <summary>
    /// How many lines are looked at to guess without a header.
    /// </summary>
    private const int LinesLookedAt = 50;

    private static readonly string[] DateNames =
        ["date", "transaction date", "posting date", "posted", "booking date", "completed date", "value date", "day"];

    private static readonly string[] DescriptionNames =
    [
        "description", "transaction description", "details", "transaction details", "payee", "merchant",
        "narrative", "name", "memo"
    ];

    private static readonly string[] AmountNames = ["amount", "transaction amount", "value"];

    private static readonly string[] MoneyInNames =
        ["paid in", "money in", "credit", "credit amount", "in", "deposits"];

    private static readonly string[] MoneyOutNames =
        ["paid out", "money out", "debit", "debit amount", "out", "withdrawals"];

    private static readonly string[] ReferenceNames =
        ["reference", "ref", "transaction reference", "transaction id", "id"];

    private static readonly string[] StatusNames = ["state", "status", "transaction status"];

    /// <summary>
    /// The columns of a CSV's lines.
    /// </summary>
    /// <param name="lines">Its lines, from the header if it has one.</param>
    public static ImportOptions Guess(IReadOnlyList<CsvLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            return new ImportOptions();
        }

        bool hasHeader = !lines[0].Fields.Any(ImportDates.LooksLikeADay);

        if (!hasHeader)
        {
            return FromContent(lines.Take(LinesLookedAt).ToList(), new ImportOptions { HasHeader = false }, []);
        }

        HashSet<int> used = [];
        List<CsvLine> data = lines.Skip(1).Take(LinesLookedAt).ToList();
        ImportOptions named = FromHeader(lines[0].Fields, data, used);

        if (data.Count == 0)
        {
            return named;
        }

        return FromContent(data, named, used);
    }

    /// <summary>
    /// The columns named in the header, each kind's most likely name first, no column used twice. Money in and out
    /// only when there's no amount. The description is the named one filled in most often, e.g. Monzo's Name over
    /// its Description, which is often empty.
    /// </summary>
    /// <param name="header">The header's names.</param>
    /// <param name="data">The first lines after the header.</param>
    /// <param name="used">The columns already used, those named added.</param>
    private static ImportOptions FromHeader(string[] header, List<CsvLine> data, HashSet<int> used)
    {
        List<string> names = header.Select(Normalise).ToList();

        int? date = Find(names, DateNames, used) ?? FindContaining(names, "date", used);
        int? description = MostFilled(names, DescriptionNames, data, used);
        int? amount = Find(names, AmountNames, used);
        int? moneyIn = null;
        int? moneyOut = null;

        if (amount is null)
        {
            moneyIn = Find(names, MoneyInNames, used);
            moneyOut = Find(names, MoneyOutNames, used);
        }

        return new ImportOptions
        {
            HasHeader = true,
            Date = date,
            Description = description,
            Amount = amount,
            MoneyIn = moneyIn,
            MoneyOut = moneyOut,
            Reference = Find(names, ReferenceNames, used),
            Status = Find(names, StatusNames, used)
        };
    }

    /// <summary>
    /// <paramref name="known"/> with the columns it hasn't got worked out from what they hold, the day first, then
    /// the amount unless there's money in or out, then the description.
    /// </summary>
    /// <param name="lines">The first lines that are transactions.</param>
    /// <param name="known">The columns known already.</param>
    /// <param name="used">The columns already used.</param>
    private static ImportOptions FromContent(List<CsvLine> lines, ImportOptions known, HashSet<int> used)
    {
        int columnCount = lines.Max(static x => x.Fields.Length);
        int? date = known.Date ?? FirstColumnWhereAll(lines, columnCount, ImportDates.LooksLikeADay, used);
        int? amount = known.Amount;

        int? moneyIn = known.MoneyIn;
        int? moneyOut = known.MoneyOut;

        if (amount is null && moneyIn is null && moneyOut is null)
        {
            amount = FirstColumnWhereAll(lines, columnCount, IsAmount, used);
        }

        if (amount is { } first && Partner(lines, columnCount, first, used) is { } second)
        {
            amount = null;
            moneyOut = first;
            moneyIn = second;
        }

        int? description = known.Description ?? LongestText(lines, columnCount, used);

        return new ImportOptions
        {
            HasHeader = known.HasHeader,
            Date = date,
            Description = description,
            Amount = amount,
            MoneyIn = moneyIn,
            MoneyOut = moneyOut,
            Reference = known.Reference,
            Status = known.Status
        };
    }

    /// <summary>
    /// The column not yet used that holds an amount on exactly the lines <paramref name="column"/> doesn't, null when
    /// <paramref name="column"/> has no gaps or none fills them. Marked used.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="columnCount">How many columns there are.</param>
    /// <param name="column">The amount column found first.</param>
    /// <param name="used">The columns already used.</param>
    private static int? Partner(List<CsvLine> lines, int columnCount, int column, HashSet<int> used)
    {
        bool hasGaps = lines.Exists(x => x.Field(column).Length == 0);

        if (!hasGaps)
        {
            return null;
        }

        for (int other = 0; other < columnCount; other++)
        {
            if (used.Contains(other))
            {
                continue;
            }

            bool fillsTheGaps = lines.TrueForAll(x => OneHoldsAnAmount(x.Field(column), x.Field(other)));

            if (fillsTheGaps)
            {
                used.Add(other);

                return other;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether one of two values is an amount and the other is empty.
    /// </summary>
    /// <param name="first">The first value.</param>
    /// <param name="second">The second value.</param>
    private static bool OneHoldsAnAmount(string first, string second)
    {
        if (first.Length == 0)
        {
            return IsAmount(second);
        }

        return second.Length == 0 && IsAmount(first);
    }

    /// <summary>
    /// Whether a value reads as an amount.
    /// </summary>
    /// <param name="value">The value.</param>
    private static bool IsAmount(string value) => ImportAmounts.TryParse(value, out _);

    /// <summary>
    /// Of the columns not yet used named one of <paramref name="candidates"/>, the one filled in on the most lines,
    /// the earlier candidate when even. Marked used.
    /// </summary>
    /// <param name="names">The header's names, normalised.</param>
    /// <param name="candidates">The names to look for, most likely first.</param>
    /// <param name="data">The first lines after the header.</param>
    /// <param name="used">The columns already used.</param>
    private static int? MostFilled(List<string> names, string[] candidates, List<CsvLine> data, HashSet<int> used)
    {
        int? best = null;
        int bestFilled = -1;

        foreach (string candidate in candidates)
        {
            int column = names.FindIndex(x => x == candidate);

            if (column < 0 || used.Contains(column))
            {
                continue;
            }

            int filled = data.Count(x => x.Field(column).Length > 0);

            if (filled > bestFilled)
            {
                best = column;
                bestFilled = filled;
            }
        }

        if (best is { } found)
        {
            used.Add(found);
        }

        return best;
    }

    /// <summary>
    /// The first column not yet used where every value that isn't empty passes <paramref name="test"/>, and one
    /// at least isn't empty. Marked used.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="columnCount">How many columns there are.</param>
    /// <param name="test">What each value must pass.</param>
    /// <param name="used">The columns already used.</param>
    private static int? FirstColumnWhereAll(List<CsvLine> lines, int columnCount, Func<string, bool> test,
        HashSet<int> used)
    {
        for (int column = 0; column < columnCount; column++)
        {
            if (used.Contains(column))
            {
                continue;
            }

            List<string> values = lines.Select(x => x.Field(column)).Where(static x => x.Length > 0).ToList();

            if (values.Count > 0 && values.TrueForAll(x => test(x)))
            {
                used.Add(column);

                return column;
            }
        }

        return null;
    }

    /// <summary>
    /// The column not yet used with the longest text on average, null when every column is used or empty.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="columnCount">How many columns there are.</param>
    /// <param name="used">The columns already used.</param>
    private static int? LongestText(List<CsvLine> lines, int columnCount, HashSet<int> used)
    {
        int? longest = null;
        double longestLength = 0;

        for (int column = 0; column < columnCount; column++)
        {
            if (used.Contains(column))
            {
                continue;
            }

            double length = lines.Average(x => x.Field(column).Length);

            if (length > longestLength)
            {
                longest = column;
                longestLength = length;
            }
        }

        if (longest is { } found)
        {
            used.Add(found);
        }

        return longest;
    }

    /// <summary>
    /// The column whose name is the earliest of <paramref name="candidates"/>, not yet used. Marked used.
    /// </summary>
    /// <param name="names">The header's names, normalised.</param>
    /// <param name="candidates">The names to look for, most likely first.</param>
    /// <param name="used">The columns already used.</param>
    private static int? Find(List<string> names, string[] candidates, HashSet<int> used)
    {
        foreach (string candidate in candidates)
        {
            int column = names.FindIndex(x => x == candidate);

            if (column >= 0 && used.Add(column))
            {
                return column;
            }
        }

        return null;
    }

    /// <summary>
    /// The first column whose name contains <paramref name="part"/>, not yet used. Marked used.
    /// </summary>
    /// <param name="names">The header's names, normalised.</param>
    /// <param name="part">What the name contains.</param>
    /// <param name="used">The columns already used.</param>
    private static int? FindContaining(List<string> names, string part, HashSet<int> used)
    {
        int column = names.FindIndex(x => x.Contains(part, StringComparison.Ordinal));

        if (column >= 0 && used.Add(column))
        {
            return column;
        }

        return null;
    }

    /// <summary>
    /// A header name in lower case, without anything in brackets, e.g. <c>Paid out (£)</c> as <c>paid out</c>.
    /// </summary>
    /// <param name="name">The name as written.</param>
    private static string Normalise(string name) =>
        Bracketed().Replace(name, "").Trim().ToLowerInvariant();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Bracketed();
}
