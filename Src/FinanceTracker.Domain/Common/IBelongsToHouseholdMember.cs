namespace FinanceTracker.Domain.Common;

/// <summary>
/// Can belong to one person in the household, such as a bill only one of them pays. One that belongs to nobody is the
/// household's as a whole. Just me leaves out what belongs to someone else.
/// </summary>
public interface IBelongsToHouseholdMember
{
    /// <summary>
    /// The household member of the owner's it belongs to, null when it's the household's as a whole.
    /// </summary>
    Guid? BelongsToHouseholdMemberId { get; }

    /// <summary>
    /// Says who it belongs to.
    /// </summary>
    /// <param name="householdMemberId">One of the owner's household members, null for the household as a whole.
    /// </param>
    void BelongTo(Guid? householdMemberId);
}
