namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// Each category's latest month against its average, furthest from it first.
/// </summary>
/// <param name="Month">The latest month, as yyyy-MM, null when the dates cover no months.</param>
/// <param name="AverageMonths">How many months before the latest the average is over.</param>
/// <param name="Categories">The categories, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more categories than shown.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record TrendsSummary(string? Month, int AverageMonths, List<CategoryTrend> Categories,
    bool MoreThanShown, string Link)
{
    /// <summary>
    /// Says when the dates cover too little for trends, or nothing matched.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The accounts it's narrowed to, null for all.
    /// </summary>
    public List<string>? OnAccounts { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
