namespace FinanceTracker.Ai.Tools.YearlyCosts;

/// <summary>
/// The user's costs that come round less often than monthly.
/// </summary>
/// <param name="SetAsidePerMonth">What to put aside a month to have every cost by its date.</param>
/// <param name="Costs">Each cost, soonest first.</param>
/// <param name="Note">How to read it.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record YearlyCostsSummary(decimal SetAsidePerMonth, List<YearlyCostFound> Costs, string Note,
    string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
