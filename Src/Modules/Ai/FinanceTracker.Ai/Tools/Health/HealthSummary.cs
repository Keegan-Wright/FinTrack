namespace FinanceTracker.Ai.Tools.Health;

/// <summary>
/// The dashboard's health figures. Savings rate, runway, bills against other spending and against income, and debt
/// against income.
/// </summary>
/// <param name="EasyAccessNow">What could be got at today, every account that isn't a card.</param>
/// <param name="RunwayMonthsNow">How many months that would last at the last month's average, null when nothing
/// was spent.</param>
/// <param name="RunwayByNeeds">Whether runway goes by spending on needs, or else by all spending.</param>
/// <param name="Months">Up to the last 12 finished months, newest first.</param>
/// <param name="Pointers">Short notes on figures past a fixed line, as the dashboard shows them.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record HealthSummary(decimal EasyAccessNow, decimal? RunwayMonthsNow, bool RunwayByNeeds,
    List<HealthMonthFound> Months, List<string> Pointers, string Link)
{
    /// <summary>
    /// Says when there are no finished months yet.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// The household's monthly income the rates count, the user's own when they chose Just me. Null when no one's is
    /// known.
    /// </summary>
    public decimal? HouseholdMonthlyIncome { get; init; }

    /// <summary>
    /// How many months the easy access money would last while that income keeps coming in. Null when the income isn't
    /// known or covers the spending.
    /// </summary>
    public decimal? RunwayMonthsWithIncome { get; init; }
}
