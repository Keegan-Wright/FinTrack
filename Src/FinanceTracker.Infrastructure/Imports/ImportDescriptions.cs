namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// A transaction's description from an OFX or QIF file's payee and memo. Banks often cut the payee short and carry on
/// in the memo, so both are kept unless one already holds the other.
/// </summary>
internal static class ImportDescriptions
{
    /// <summary>
    /// The payee and memo together, either alone when the other is empty or within it, null when both are empty.
    /// </summary>
    /// <param name="payee">Who it was with.</param>
    /// <param name="memo">The bank's note on it.</param>
    public static string? Join(string? payee, string? memo)
    {
        string name = payee?.Trim() ?? "";
        string note = memo?.Trim() ?? "";

        if (name.Length == 0 && note.Length == 0)
        {
            return null;
        }

        if (note.Length == 0 || name.Contains(note, StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        if (name.Length == 0 || note.Contains(name, StringComparison.OrdinalIgnoreCase))
        {
            return note;
        }

        return $"{name} {note}";
    }
}
