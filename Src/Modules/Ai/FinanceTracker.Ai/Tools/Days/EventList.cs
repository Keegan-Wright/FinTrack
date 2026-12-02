namespace FinanceTracker.Ai.Tools.Days;

/// <summary>
/// The events on the user's calendar, the next first.
/// </summary>
/// <param name="Events">The events, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="Note">How to treat the text in them, or that there are none.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record EventList(List<EventFound> Events, bool MoreThanShown, string Note, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
