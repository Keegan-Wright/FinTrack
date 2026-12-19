using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Ai.Tools.Budgets;

/// <summary>
/// How a one-off budget is doing, or how it went, over all of its days.
/// </summary>
/// <param name="Name">The budget's name.</param>
/// <param name="State">Upcoming, Running or Ended.</param>
/// <param name="StartsOn">Its first day.</param>
/// <param name="EndsOn">Its last day.</param>
/// <param name="Total">What can be spent over all of it.</param>
/// <param name="Spent">What's been spent so far, positive, what was paid before it started included.</param>
/// <param name="Remaining">What's left, negative when overspent.</param>
public sealed record OneOffBudgetSummary(
    string Name,
    OneOffBudgetState State,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal Total,
    decimal Spent,
    decimal Remaining)
{
    /// <summary>
    /// The first day spending counts from, before <see cref="StartsOn"/> when what's paid ahead counts.
    /// </summary>
    public DateOnly CountsFrom { get; init; }

    /// <summary>
    /// How much of what's spent was paid before its first day.
    /// </summary>
    public decimal PaidBefore { get; init; }

    /// <summary>
    /// How much of what's spent is still pending.
    /// </summary>
    public decimal Pending { get; init; }

    /// <summary>
    /// Whether spending is at or below a steady pace, null unless it's running.
    /// </summary>
    public bool? OnPace { get; init; }

    /// <summary>
    /// What a steady pace would have spent by now, null unless it's running.
    /// </summary>
    public decimal? ExpectedByNow { get; init; }

    /// <summary>
    /// What it will have spent by its last day at this pace, null unless that's over its total.
    /// </summary>
    public decimal? OnPaceFor { get; init; }

    /// <summary>
    /// The savings goal it's saved up for in, null for none.
    /// </summary>
    public string? SavingsGoal { get; init; }

    /// <summary>
    /// What that goal has saved, null without one.
    /// </summary>
    public decimal? Saved { get; init; }

    /// <summary>
    /// What to save each month to have what's left of the total by its first day, null unless it's still to start and
    /// has a goal.
    /// </summary>
    public decimal? SaveEachMonth { get; init; }

    /// <summary>
    /// Whether what it counts is left out of the monthly budgets.
    /// </summary>
    public bool KeptOutOfMonthlyBudgets { get; init; }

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
