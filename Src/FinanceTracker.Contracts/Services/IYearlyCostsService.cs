using FinanceTracker.Contracts.YearlyCosts;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's costs that come round less often than monthly, from bills paid quarterly or yearly and yearly
/// calendar events with an amount, and the savings goals putting money aside for them.
/// </summary>
public interface IYearlyCostsService
{
    /// <summary>
    /// Each cost with what to put aside for it a month, and the total.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<YearlyCosts.YearlyCosts> GetYearlyCostsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// As <see cref="GetYearlyCostsAsync(CancellationToken)"/> gives them, or with everything the user
    /// sees whichever view they chose.
    /// </summary>
    /// <param name="ignoreView">Whether to include everything, for figures the Just me switch mustn't change, such as
    /// their payday allocation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<YearlyCosts.YearlyCosts> GetYearlyCostsAsync(bool ignoreView, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the savings goal one of the user's own quarterly or yearly bills puts money aside in, aimed at its next
    /// payment and moved on to the one after once each is due. Validate it with
    /// <see cref="Validation.SaveYearlyCostGoalValidator"/> first. A yearly event's goal is set on the event.
    /// </summary>
    /// <param name="billId">The bill.</param>
    /// <param name="goal">The goal, a new one or none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The yearly costs as they stand after.</returns>
    /// <exception cref="NotFoundException">The user has no bill with <paramref name="billId"/>, or no goal with the
    /// id given.</exception>
    Task<YearlyCosts.YearlyCosts> SetBillGoalAsync(Guid billId, SaveYearlyCostGoal goal,
        CancellationToken cancellationToken);
}
