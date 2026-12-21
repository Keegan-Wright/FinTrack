namespace FinanceTracker.Domain.OpenBanking.Transactions;

// Who in the household it belongs to.
public sealed partial class BankTransaction
{
    /// <inheritdoc/>
    /// <remarks>Said by the user, or by a rule, see <see cref="BelongingRuleId"/>.</remarks>
    public Guid? BelongsToHouseholdMemberId { get; private set; }

    /// <summary>
    /// The rule that said who it belongs to, null when no rule did.
    /// </summary>
    public Guid? BelongingRuleId { get; private set; }

    /// <summary>
    /// Whether the user said who it belongs to, so rules leave it as they said, even the household as a whole.
    /// </summary>
    public bool BelongingSetByUser { get; private set; }

    /// <summary>
    /// Says who it belongs to by hand. Rules leave it as it is from then on.
    /// </summary>
    /// <param name="householdMemberId">One of the owner's household members, null for the household as a whole.
    /// </param>
    public void BelongTo(Guid? householdMemberId)
    {
        BelongsToHouseholdMemberId = householdMemberId;
        BelongingRuleId = null;
        BelongingSetByUser = true;
    }

    /// <summary>
    /// Makes it the household's as a whole again as its member is going, whoever said it was theirs. Rules can say
    /// again.
    /// </summary>
    public void ForgetBelonging()
    {
        BelongsToHouseholdMemberId = null;
        BelongingRuleId = null;
        BelongingSetByUser = false;
    }
}
