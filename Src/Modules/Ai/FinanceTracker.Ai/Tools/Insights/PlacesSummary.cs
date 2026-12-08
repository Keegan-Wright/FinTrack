namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// Where the user spent, the most first.
/// </summary>
/// <param name="From">The first day, null for no start.</param>
/// <param name="To">The last day, null up to the end of the month just ended.</param>
/// <param name="Places">The places, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more places than shown.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record PlacesSummary(DateOnly? From, DateOnly? To, List<PlaceFound> Places, bool MoreThanShown,
    string Link)
{
    /// <summary>
    /// The dates it covers in words.
    /// </summary>
    public string Period => ToolText.Period(From, To);

    /// <summary>
    /// Says when nothing matched.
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
