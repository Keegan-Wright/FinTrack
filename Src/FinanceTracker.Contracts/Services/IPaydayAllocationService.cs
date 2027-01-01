using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's payday allocation. It says how each payday's money is shared out over their budgets,
/// savings goals, debts, bills and places FinTrack doesn't see. One per user. Only the household's
/// pay can be shown to others, those who pay in, and only they can change it.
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

    /// <summary>
    /// Ticks a line of this payday's allocation off, or unticks it so what's seen no longer ticks it.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <param name="tick">Whether it's done.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The allocation, worked out for this payday.</returns>
    /// <exception cref="NotFoundException">There's no allocation set up, or it has no such line.</exception>
    /// <exception cref="RuleBrokenException">The line has no money to move.</exception>
    Task<YourPaydayAllocation> TickLineAsync(Guid lineId, TickPaydayLine tick, CancellationToken cancellationToken);

    /// <summary>
    /// Sets an amount for a line for this payday alone, or clears it.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <param name="change">The amount.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The allocation, worked out for this payday.</returns>
    /// <exception cref="NotFoundException">There's no allocation set up, or it has no such line.</exception>
    /// <exception cref="RuleBrokenException">The line takes what's left, so can't have an amount.</exception>
    Task<YourPaydayAllocation> ChangeLineAmountAsync(Guid lineId, ChangePaydayLineAmount change,
        CancellationToken cancellationToken);

    /// <summary>
    /// Ticks one of this payday's transfers off, or unticks it so what's seen no longer ticks it. Only the household's
    /// pay has transfers.
    /// </summary>
    /// <param name="transferId">The transfer.</param>
    /// <param name="tick">Whether it's done.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The allocation, worked out for this payday.</returns>
    /// <exception cref="NotFoundException">There's no allocation set up, or it has no such transfer.</exception>
    Task<YourPaydayAllocation> TickTransferAsync(Guid transferId, TickPaydayLine tick,
        CancellationToken cancellationToken);

    /// <summary>
    /// The household allocations of people the user is linked with who let them see theirs, as they pay in. Each as it
    /// was last worked out this payday, those with none yet left out.
    /// </summary>
    Task<List<SharedPaydayAllocation>> GetSharedWithYouAsync(CancellationToken cancellationToken);
}
