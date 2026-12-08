namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// Spending by category in two months side by side, the biggest change first.
/// </summary>
/// <param name="Month">The month looked at, as yyyy-MM.</param>
/// <param name="Against">The month it's set against, as yyyy-MM, null when the dates cover only one.</param>
/// <param name="Total">All spending in both months.</param>
/// <param name="Categories">Each category, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more categories than shown.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record CategoryComparisonSummary(string Month, string? Against, CategoryMonths Total,
    List<CategoryMonths> Categories, bool MoreThanShown, string Link)
{
    /// <summary>
    /// Says when there's only one month to compare.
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
