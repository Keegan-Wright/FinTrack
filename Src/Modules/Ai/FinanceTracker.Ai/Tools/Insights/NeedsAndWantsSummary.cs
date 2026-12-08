namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// Needs, wants and savings each month against the split the user aims for.
/// </summary>
/// <param name="NeedsAim">The percentage of money in the user aims to spend on needs.</param>
/// <param name="WantsAim">The percentage of money in the user aims to spend on wants.</param>
/// <param name="SavingsAim">The percentage of money in the user aims to save.</param>
/// <param name="Months">Each month, newest first, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record NeedsAndWantsSummary(int NeedsAim, int WantsAim, int SavingsAim, List<GroupMonth> Months,
    string Link)
{
    /// <summary>
    /// Says when no tags are grouped yet, or nothing matched.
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
