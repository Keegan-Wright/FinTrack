namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// A savings goal as an allocation needs it.
/// </summary>
/// <param name="Id">The goal.</param>
/// <param name="Name">Its name.</param>
/// <param name="MonthlyContribution">What the user plans to put in each month.</param>
/// <param name="IsReached">Whether it's been reached, so nothing more is asked.</param>
public sealed record AllocationGoal(Guid Id, string Name, decimal MonthlyContribution, bool IsReached);
