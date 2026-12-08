namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// What the user spent each day over a period, with their paydays.
/// </summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
/// <param name="Spent">What was spent over the whole period.</param>
/// <param name="Days">Each day with spending, oldest first. Days not listed had nothing spent.</param>
/// <param name="Paydays">The paydays in the period.</param>
/// <param name="NextPayday">The next payday after today, null when it isn't known.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record DailySpending(DateOnly From, DateOnly To, decimal Spent, List<DaySpent> Days,
    List<DateOnly> Paydays, DateOnly? NextPayday, string Link)
{
    /// <summary>
    /// Says when nothing was spent.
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
