using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's payday allocation. It says how each payday's money is shared out over their budgets,
/// savings goals, debts, bills and places FinTrack doesn't see. One per user, never shared.
/// </summary>
public interface IPaydayAllocationService
{
    /// <summary>
    /// The user's allocation, and this payday worked out from their budgets, goals, debts and bills as they stand.
    /// Until they set one up, one suggested from those instead, worked out too once their pay is known.
    /// </summary>
    Task<YourPaydayAllocation> GetAllocationAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The accounts, budgets, savings goals and debts the user can choose from for their allocation.
    /// </summary>
    Task<PaydayAllocationChoices> GetChoicesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Sets up the user's allocation, or replaces everything about it. Validate the request with
    /// <see cref="Validation.SavePaydayAllocationValidator"/> first. New lines are given ids.
    /// </summary>
    /// <returns>The allocation as stored, worked out for this payday.</returns>
    /// <exception cref="NotFoundException">The account, a destination account, or a line's budget, goal or debt
    /// isn't one the user sees.</exception>
    Task<YourPaydayAllocation> SaveAllocationAsync(SavePaydayAllocation allocation,
        CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the user's allocation.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    Task<bool> DeleteAllocationAsync(CancellationToken cancellationToken);
}
