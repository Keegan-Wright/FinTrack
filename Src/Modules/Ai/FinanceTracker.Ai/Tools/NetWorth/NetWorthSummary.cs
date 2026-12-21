namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// The user's net worth now and how it's moved.
/// </summary>
/// <param name="Now">The latest net worth, null when there's no balance history yet.</param>
/// <param name="ChangeThisMonth">How much it's moved since the month started, null without the history.</param>
/// <param name="ChangeThisYear">How much it's moved since the year started, null without the history.</param>
/// <param name="HistoryStarts">The first day there's any history for, null when there's none yet.</param>
/// <param name="ChangeSinceHistoryStarts">How much it's moved since the history starts, null without a later day to
/// compare.</param>
/// <param name="Note">Says when there's no history, or it's too short for the change this year, null when
/// neither.</param>
/// <param name="Parts">What makes up today's net worth.</param>
/// <param name="Months">Month by month, oldest first, at most the last 24.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record NetWorthSummary(NetWorthMonth? Now, decimal? ChangeThisMonth, decimal? ChangeThisYear,
    DateOnly? HistoryStarts, decimal? ChangeSinceHistoryStarts, string? Note, List<NetWorthPart> Parts,
    List<NetWorthMonth> Months, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// The accounts and cards in another currency, left out of every figure here as money isn't converted.
    /// </summary>
    public List<NetWorthOtherCurrency> NotCounted { get; init; } = [];
}
