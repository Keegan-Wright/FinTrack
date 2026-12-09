using FinanceTracker.Contracts.SettleUp;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// What's owed between the user and the people in their household, from payments they split with them, and settling
/// it up. No money is moved, settling records what already happened.
/// </summary>
public interface ISettleUpService
{
    /// <summary>
    /// Each person with a balance. The user's household members, and linked users who have the user as one of theirs.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<SettleUpPerson> GetPeopleAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Records money that settled up some of what's owed with a household member.
    /// </summary>
    /// <param name="householdMemberId">The user's household member.</param>
    /// <param name="request">What was paid.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The person as they are now.</returns>
    /// <exception cref="NotFoundException">The member isn't the user's, or the payment isn't one offered.
    /// </exception>
    /// <exception cref="RuleBrokenException">The user paid a linked user, who records it from their side.</exception>
    Task<SettleUpPerson> SettleAsync(Guid householdMemberId, RecordSettlement request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Takes back a settlement the user recorded.
    /// </summary>
    /// <param name="settlementId">The settlement.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">It isn't one the user recorded.</exception>
    Task RemoveSettlementAsync(Guid settlementId, CancellationToken cancellationToken);

    /// <summary>
    /// Says a payment offered isn't settling up, so it isn't offered again.
    /// </summary>
    /// <param name="transactionId">The payment.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task DismissPaymentAsync(Guid transactionId, CancellationToken cancellationToken);
}
