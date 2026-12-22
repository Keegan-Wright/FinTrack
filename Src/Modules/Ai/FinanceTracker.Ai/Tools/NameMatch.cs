namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Finds what a model named, which is rarely spelt just as the user did.
/// </summary>
internal static class NameMatch
{
    /// <summary>
    /// The one thing with a name, ignoring capital letters, otherwise the only one whose name holds it. Null when
    /// there's none, or it could be several.
    /// </summary>
    /// <param name="items">The things.</param>
    /// <param name="name">The name.</param>
    /// <param name="nameOf">Gives a thing's name.</param>
    public static T? Find<T>(IReadOnlyList<T> items, string name, Func<T, string> nameOf)
        where T : class
    {
        string wanted = name.Trim();

        List<T> exact = items
            .Where(x => string.Equals(nameOf(x), wanted, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (exact.Count == 1)
        {
            return exact[0];
        }

        List<T> holding = items
            .Where(x => nameOf(x).Contains(wanted, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return exact.Count == 0 && holding.Count == 1 ? holding[0] : null;
    }

    /// <summary>
    /// Says nothing has a name, with the names there are.
    /// </summary>
    /// <param name="kind">What it was looked for among, e.g. <c>debt</c>.</param>
    /// <param name="name">The name.</param>
    /// <param name="names">The names there are.</param>
    public static ToolRefusal Refuse(string kind, string name, IEnumerable<string> names) =>
        new($"The user has no one {kind} that {name} clearly means, so nothing was looked up. Call again with a name " +
            "from this list, or tell them none fits.")
        {
            Names = names.ToList()
        };

    /// <summary>
    /// Whether a bank's name is the one asked for, e.g. <c>Example Bank</c> for <c>example</c>. Banks' full names are
    /// rarely what people call them, so the start of one is enough when it ends on a whole word.
    /// </summary>
    /// <param name="bank">The bank.</param>
    /// <param name="asked">The name asked for.</param>
    public static bool IsBank(string bank, string asked)
    {
        string wanted = asked.Trim();

        if (wanted.Length == 0 || !bank.StartsWith(wanted, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return bank.Length == wanted.Length || !char.IsLetterOrDigit(bank[wanted.Length]);
    }
}
