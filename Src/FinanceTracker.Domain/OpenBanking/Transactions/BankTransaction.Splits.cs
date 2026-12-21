using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// Its parts, when it's split across tags or household members.
public sealed partial class BankTransaction
{
    private readonly List<TransactionSplit> _splits = [];

    /// <summary>
    /// The parts the user split it into, adding up to <see cref="Amount"/>, empty when it isn't split. A split
    /// transaction's <see cref="CustomClassificationIds"/> are its parts' tags.
    /// </summary>
    public IReadOnlyList<TransactionSplit> Splits => _splits.AsReadOnly();

    /// <summary>
    /// Whether the user split it, see <see cref="Splits"/>.
    /// </summary>
    public bool IsSplit => _splits.Count > 0;

    /// <summary>
    /// The rule that split it, null when the user did or it isn't split. A rule's split is taken back when the rule no
    /// longer splits it, the user's never is.
    /// </summary>
    public Guid? SplitRuleId { get; private set; }

    /// <summary>
    /// How much of it counts under any of <paramref name="tagIds"/>, e.g. for a budget. The parts tagged with one of
    /// them when it's split, otherwise all of it when it has one of them, otherwise nothing.
    /// </summary>
    /// <param name="tagIds">The tags to count under.</param>
    public decimal AmountUnder(IReadOnlyCollection<Guid> tagIds)
    {
        ArgumentNullException.ThrowIfNull(tagIds);

        if (IsSplit)
        {
            return _splits.Where(x => x.TagId is { } tagId && tagIds.Contains(tagId)).Sum(static x => x.Amount);
        }

        if (_customClassificationIds.Exists(tagIds.Contains))
        {
            return Amount;
        }

        return 0;
    }

    /// <summary>
    /// The user splits the transaction into <paramref name="parts"/>, replacing any split before. Its tags become the
    /// parts tags and, as when tagging by hand, rules leave them alone from now on.
    /// </summary>
    /// <param name="parts">At least two, each signed like the transaction, adding up to its amount.</param>
    /// <param name="tags">The tags the parts count under.</param>
    /// <param name="by">Who splits it, the owner or someone they let change it. Parts can use their own tags, those
    /// shared with them, or a tag already on the transaction, which may be the other person's.</param>
    /// <param name="sharedWithThem">The tags another person has shared with <paramref name="by"/>.</param>
    /// <exception cref="InvalidOperationException">It's pending, so its amount may still change, a tag is neither
    /// <paramref name="by"/>'s nor already on it, or a part is for a household member when it's money in or
    /// <paramref name="by"/> isn't its owner.</exception>
    /// <exception cref="ArgumentException">The parts don't add up, are signed the other way or are zero, there's
    /// only one, or a part's tag isn't among <paramref name="tags"/>.</exception>
    public void Split(IReadOnlyList<TransactionSplit> parts, IReadOnlyCollection<CustomClassification> tags, Guid by,
        IReadOnlyCollection<Guid>? sharedWithThem = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(tags);

        if (IsPending)
        {
            throw new DomainRuleException("A pending transaction can't be split until the bank settles it.");
        }

        if (tags.Any(x => x.UserId != by && !HasTag(x.Id) && sharedWithThem?.Contains(x.Id) != true))
        {
            throw new DomainRuleException("Cannot apply another user's classification to this transaction.");
        }

        foreach (CustomClassification tag in tags.Where(x => !HasTag(x.Id)))
        {
            EnsureEitherOfTheirs(tag.UserId, by, "tag");
        }

        CheckParts(parts, tags);
        CheckMembersParts(parts, by);

        _splits.Clear();
        _splits.AddRange(parts);
        SplitRuleId = null;

        _customClassificationIds.Clear();
        _customClassificationIds.AddRange(parts.Select(static x => x.TagId).OfType<Guid>().Distinct());
        _ruleTags.Clear();
        TagsSetByUser = true;
    }

    /// <summary>
    /// The user puts the transaction back together. It keeps its parts' tags, on the whole amount, and as with tags set
    /// by hand rules leave it alone from now on, so a rule doesn't split it again.
    /// </summary>
    /// <returns>Whether it was split.</returns>
    public bool Unsplit()
    {
        if (!IsSplit)
        {
            return false;
        }

        _splits.Clear();
        SplitRuleId = null;
        TagsSetByUser = true;

        return true;
    }

    /// <summary>
    /// Undoes a split. A rule's takes its parts' tags with it, the user's leaves them on the whole.
    /// </summary>
    private void ClearSplit()
    {
        if (SplitRuleId is not null)
        {
            _customClassificationIds.Clear();
        }

        _splits.Clear();
        SplitRuleId = null;
    }

    /// <summary>
    /// Checks a split before it's made.
    /// </summary>
    /// <param name="parts">The parts to split it into.</param>
    /// <param name="tags">The tags the parts may have.</param>
    /// <exception cref="ArgumentException">There are fewer than two parts, a part goes the wrong way or is 0, they
    /// don't add up to the amount, or a part's tag doesn't exist.</exception>
    private void CheckParts(IReadOnlyList<TransactionSplit> parts, IReadOnlyCollection<CustomClassification> tags)
    {
        if (parts.Count < 2)
        {
            throw new ArgumentException("Split it into at least two parts.", nameof(parts));
        }

        if (parts.Any(x => x.Amount == 0 || Math.Sign(x.Amount) != Math.Sign(Amount)))
        {
            string direction = Amount < 0 ? "out" : "in";
            throw new ArgumentException($"Each part must be money {direction}, like the transaction.", nameof(parts));
        }

        if (parts.Sum(static x => x.Amount) != Amount)
        {
            throw new ArgumentException("The parts must add up to the transaction's amount.", nameof(parts));
        }

        if (parts.Any(part => part.TagId is { } tagId && !tags.Any(tag => tag.Id == tagId)))
        {
            throw new ArgumentException("One of the parts' tags doesn't exist.", nameof(parts));
        }
    }

    /// <summary>
    /// The parts for household members, each a member's share of the owner's payment.
    /// </summary>
    public IEnumerable<TransactionSplit> MembersParts() => _splits.Where(static x => x.HouseholdMemberId is not null);

    /// <summary>
    /// Checks the parts given to household members. Only the owner shares their own payments, as the members are
    /// theirs, and only money out, which is what's owed back.
    /// </summary>
    /// <param name="parts">The parts to split it into.</param>
    /// <param name="by">Who splits it.</param>
    /// <exception cref="DomainRuleException">A part is for a member and it's money in, or not the owner's.</exception>
    private void CheckMembersParts(IReadOnlyList<TransactionSplit> parts, Guid by)
    {
        if (!parts.Any(static x => x.HouseholdMemberId is not null))
        {
            return;
        }

        if (Amount > 0)
        {
            throw new DomainRuleException("Only money out can be shared with someone.");
        }

        if (by != UserId)
        {
            throw new DomainRuleException("Only the account's owner can share a payment with someone.");
        }
    }
}
