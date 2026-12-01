namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Tells the numbers in tools' results apart by name, as JSON doesn't say which are money.
/// </summary>
internal static class ToolNumbers
{
    /// <summary>
    /// The counts.
    /// </summary>
    private static readonly HashSet<string> Counts = ["transactions", "position", "monthsLeft"];

    /// <summary>
    /// How the names of percentages end.
    /// </summary>
    private static readonly string[] PercentEndings = ["Percent", "Rate"];

    /// <summary>
    /// Whether a number counts things.
    /// </summary>
    /// <param name="name">Its name in the result.</param>
    public static bool IsCount(string name) => Counts.Contains(name);

    /// <summary>
    /// Whether a number is a percentage.
    /// </summary>
    /// <param name="name">Its name in the result.</param>
    public static bool IsPercent(string name) =>
        PercentEndings.Any(x => name.EndsWith(x, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether a number is an amount of money, as any other is.
    /// </summary>
    /// <param name="name">Its name in the result.</param>
    public static bool IsAmount(string name) => !IsCount(name) && !IsPercent(name);
}
