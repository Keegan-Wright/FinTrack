namespace FinanceTracker.Ai.Tools.Days;

/// <summary>
/// What happened, or is due, on some days, in order.
/// </summary>
/// <param name="Items">What there is, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there was more than shown.</param>
/// <param name="Note">How to read it, or that there's nothing.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record DayList(List<DayItem> Items, bool MoreThanShown, string Note, string Link)
{
    /// <summary>
    /// The dates it covers in words.
    /// </summary>
    public required string Period { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
