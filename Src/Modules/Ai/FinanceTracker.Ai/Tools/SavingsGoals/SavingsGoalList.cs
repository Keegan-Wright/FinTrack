namespace FinanceTracker.Ai.Tools.SavingsGoals;

/// <summary>
/// The user's savings goals.
/// </summary>
/// <param name="Goals">Each goal.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record SavingsGoalList(List<SavingsGoalSummary> Goals, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// Says that the user keeps none, null when they do.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// What the goal asked for by name had saved at the end of each month, oldest first, at most the last
    /// <see cref="SavingsGoalTools.MostMonths"/>. Null when none was, or it has no history.
    /// </summary>
    public List<SavedInGoal>? History { get; init; }
}
