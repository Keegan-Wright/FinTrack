using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// The ids rows of an import file are kept under, so the same row in a later file, e.g. one whose days overlap, is
/// known to be in already. Made from the row's day, amount, description and reference, with how many rows just the
/// same came before it, as banks export whole days.
/// </summary>
internal static class ImportRowIds
{
    /// <summary>
    /// What every imported row's id starts with, telling them apart from a bank's own.
    /// </summary>
    public const string Prefix = "import:";

    /// <summary>
    /// Each row's id, in the rows' order.
    /// </summary>
    /// <param name="rows">The file's rows, in its order.</param>
    public static List<string> For(IReadOnlyList<ImportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        Dictionary<string, int> seen = new(StringComparer.Ordinal);
        List<string> ids = [];

        foreach (ImportRow row in rows)
        {
            string key = Key(row);
            int before = seen.GetValueOrDefault(key);
            seen[key] = before + 1;

            ids.Add(Prefix + Hash($"{key}|{before}"));
        }

        return ids;
    }

    /// <summary>
    /// What makes a row itself, e.g. <c>2026-12-03|-3.50|COFFEE SHOP|</c>.
    /// </summary>
    /// <param name="row">The row.</param>
    private static string Key(ImportRow row)
    {
        string day = row.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string amount = row.Amount.ToString("0.00####", CultureInfo.InvariantCulture);

        return $"{day}|{amount}|{row.Description}|{row.Reference}";
    }

    /// <summary>
    /// The first 128 bits of the text's SHA-256, as hex.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string Hash(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));

        return Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }
}
