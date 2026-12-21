namespace FinanceTracker.Client.Components.Connections;

/// <summary>
/// Compares a bank's names across aggregators, which don't always call it the same, e.g. Lloyds and Lloyds Bank.
/// </summary>
public static class BankNames
{
    /// <summary>
    /// Whether two names are the same bank, one containing the other once case, spaces and punctuation are ignored.
    /// </summary>
    /// <param name="first">One name.</param>
    /// <param name="second">The other.</param>
    public static bool AreAlike(string first, string second)
    {
        string shorter = Plain(first);
        string longer = Plain(second);

        if (shorter.Length > longer.Length)
        {
            (shorter, longer) = (longer, shorter);
        }

        return shorter.Length > 0 && longer.Contains(shorter, StringComparison.Ordinal);
    }

    /// <summary>
    /// The name's letters and digits in lower case.
    /// </summary>
    /// <param name="name">The name.</param>
    private static string Plain(string name) =>
        string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
