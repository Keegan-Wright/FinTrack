namespace FinanceTracker.Ai.Tools.Budgets;

/// <summary>
/// The user's one-off budgets.
/// </summary>
/// <param name="Budgets">Each budget, those running first, then those to come, then those that ended.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record OneOffBudgetsFound(List<OneOffBudgetSummary> Budgets, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// Says that the user keeps none, null when they do.
    /// </summary>
    public string? Note { get; init; }
}
