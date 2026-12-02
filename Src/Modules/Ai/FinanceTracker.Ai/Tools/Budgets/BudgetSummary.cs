using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Ai.Tools.Budgets;

/// <summary>
/// How one budget is doing this month.
/// </summary>
/// <param name="Name">The budget's name.</param>
/// <param name="Available">What can be spent this month, its limit plus anything carried in.</param>
/// <param name="Spent">What's been spent so far, positive.</param>
/// <param name="Remaining">What's left, negative when overspent.</param>
/// <param name="OnPace">Whether spending is at or below where it should be by now.</param>
public sealed record BudgetSummary(string Name, decimal Available, decimal Spent, decimal Remaining, bool OnPace)
{
    /// <summary>
    /// The month's limit, before anything carried in.
    /// </summary>
    public decimal Limit { get; init; }

    /// <summary>
    /// What was carried in from the month before, negative when overspending was.
    /// </summary>
    public decimal CarriedIn { get; init; }

    /// <summary>
    /// How much of what's spent is still pending.
    /// </summary>
    public decimal Pending { get; init; }

    /// <summary>
    /// What a steady pace would have spent by now.
    /// </summary>
    public decimal ExpectedByNow { get; init; }

    /// <summary>
    /// What it carries into the next month. None, CarryUnderspend or CarryBoth.
    /// </summary>
    public RolloverMode? Rollover { get; init; }

    /// <summary>
    /// The tags it covers, empty for all spending on its accounts.
    /// </summary>
    public List<string>? Tags { get; init; }

    /// <summary>
    /// The accounts it covers, empty for all. One the user can't see is named as private.
    /// </summary>
    public List<string>? OnAccounts { get; init; }

    /// <summary>
    /// Whether everything it covered was deleted, so nothing counts towards it.
    /// </summary>
    public bool CoversNothing { get; init; }

    /// <summary>
    /// Whether it counts spending on everyone's accounts the user shares with, rather than only theirs.
    /// </summary>
    public bool IsHousehold { get; init; }

    /// <summary>
    /// Who shares it with the user, null when it's their own.
    /// </summary>
    public string? SharedBy { get; init; }
}
