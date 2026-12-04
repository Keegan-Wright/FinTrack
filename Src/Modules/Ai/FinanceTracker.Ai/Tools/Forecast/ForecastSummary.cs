namespace FinanceTracker.Ai.Tools.Forecast;

/// <summary>
/// The user's cash flow forecast.
/// </summary>
/// <param name="SafeToSpendPerDay">What can be spent each day until <paramref name="SpendUntil"/> on top of what's
/// forecast.</param>
/// <param name="SpendUntil">The last day safe to spend covers, the day before the next payday or the end of the month
/// without pay to go by.</param>
/// <param name="LowestBalance">The lowest balance of every account but savings together up to
/// <paramref name="SpendUntil"/>, what safe to spend goes by.</param>
/// <param name="LowestOn">The first day it's that low.</param>
/// <param name="GoesBelowZero">Whether it goes below nothing before then.</param>
/// <param name="Days">The days up to the last asked for with money coming in or going out, and that last day.</param>
/// <param name="Note">How to read it.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record ForecastSummary(decimal SafeToSpendPerDay, DateOnly SpendUntil, decimal LowestBalance,
    DateOnly LowestOn, bool GoesBelowZero, List<ForecastDayFound> Days, string Note, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// The next payday, null when FinTrack hasn't picked up the user's pay.
    /// </summary>
    public DateOnly? NextPayday { get; init; }

    /// <summary>
    /// The last day the forecast goes to.
    /// </summary>
    public DateOnly? ForecastEnds { get; init; }
}
