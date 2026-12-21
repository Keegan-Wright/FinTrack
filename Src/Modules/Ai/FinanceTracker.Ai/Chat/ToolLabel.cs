namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Tools in words.
/// </summary>
internal static class ToolLabel
{
    private static readonly string[] Verbs = ["get_", "list_", "search_"];

    /// <summary>
    /// What a tool looks up, e.g. <c>Upcoming payments</c> for <c>get_upcoming_payments</c>.
    /// </summary>
    /// <param name="tool">The tool's name.</param>
    public static string For(string tool)
    {
        string what = tool;

        foreach (string verb in Verbs)
        {
            if (what.StartsWith(verb, StringComparison.Ordinal))
            {
                what = what[verb.Length..];
                break;
            }
        }

        if (what.Length == 0)
        {
            return tool;
        }

        return $"{char.ToUpperInvariant(what[0])}{what[1..].Replace('_', ' ')}";
    }
}
