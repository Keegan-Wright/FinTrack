namespace FinanceTracker.Ai.Tools.MoneyOwed;

/// <summary>
/// Money the user expects back, still to come first by the day it's due, then what came back, newest first.
/// </summary>
/// <param name="StillToCome">How much is still to come, all added up.</param>
/// <param name="Late">How many are still to come after the day they were due.</param>
/// <param name="Owed">Each, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record MoneyOwedSummary(decimal StillToCome, int Late, List<OwedFound> Owed, bool MoreThanShown,
    string Link)
{
    /// <summary>
    /// Says when nothing is expected back.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
