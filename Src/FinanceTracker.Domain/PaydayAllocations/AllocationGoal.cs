namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// A savings goal as an allocation needs it.
/// </summary>
/// <param name="Id">The goal.</param>
/// <param name="Name">Its name.</param>
/// <param name="MonthlyContribution">What the user plans to put in each month.</param>
/// <param name="IsReached">Whether it's been reached, so nothing more is asked.</param>
/// <param name="SetAside">What to put aside a month for the one-off budget it saves for, asked in place of
/// <paramref name="MonthlyContribution"/>. Null when it saves for none.</param>
public sealed record AllocationGoal(
    Guid Id,
    string Name,
    decimal MonthlyContribution,
    bool IsReached,
    decimal? SetAside = null);
