using FinanceTracker.Contracts.NetWorth;

namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// The user's net worth carried forward to the age they chose, in today's money.
/// </summary>
/// <param name="Note">What the figures are, or why there are none.</param>
/// <param name="TargetAge">The age it looks ahead to.</param>
/// <param name="AtTargetAge">The net worth at that age, null when there's no projection.</param>
/// <param name="WithoutHome">The middle figure at that age less the home and its mortgages, null without a
/// home.</param>
/// <param name="MonthlySaving">The saving a month assumed.</param>
/// <param name="SavingFrom">Where that saving comes from.</param>
/// <param name="Ages">Every 5 years and the target age, youngest first.</param>
/// <param name="PaidOff">The debts paid off on the way.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record NetWorthProjectionSummary(string Note, int TargetAge, ProjectedAge? AtTargetAge,
    decimal? WithoutHome, decimal MonthlySaving, string SavingFrom, List<ProjectedAge> Ages,
    List<ProjectedPayoff> PaidOff, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// What's added to assets a month on top of the saving, e.g. into a pension.
    /// </summary>
    public decimal MonthlyIntoAssets { get; init; }

    /// <summary>
    /// What takes today's net worth to the target age's, null when there's no projection.
    /// </summary>
    public ProjectionBreakdown? Breakdown { get; init; }

    /// <summary>
    /// The user's goal, null without one.
    /// </summary>
    public ProjectedGoal? Goal { get; init; }

    /// <summary>
    /// The withdrawals the figures count, soonest first, null without any.
    /// </summary>
    public List<ProjectedWithdrawal>? Withdrawals { get; init; }
}
