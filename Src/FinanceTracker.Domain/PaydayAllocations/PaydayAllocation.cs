using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// How the user shares out each payday's money over budgets, savings goals, debts, bills and places FinTrack doesn't
/// see, in the order they want them filled. One per user, worked out each payday by
/// <see cref="PaydayAllocationCalculator"/>.
/// </summary>
public sealed class PaydayAllocation : AggregateRoot
{
    /// <summary>
    /// The most lines one can have.
    /// </summary>
    public const int MaximumLines = 50;

    private readonly List<AllocationLine> _lines = [];
    private readonly List<AllocationPayer> _payers = [];

    [Obsolete("EF Use Only")]
    private PaydayAllocation()
    {
    }

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="accountId">The account the money arrives in.</param>
    /// <param name="basis">What's shared out.</param>
    /// <param name="fixedAmount">The amount for <see cref="AllocationBasis.FixedAmount"/>, otherwise null.</param>
    /// <param name="fromAccountId">The account the money is moved in from, for <see cref="AllocationBasis.MovedIn"/>,
    /// otherwise null.</param>
    /// <exception cref="DomainRuleException">The basis doesn't fit with the amount or the account it comes
    /// from.</exception>
    public PaydayAllocation(Guid userId, Guid accountId, AllocationBasis basis, decimal? fixedAmount,
        Guid? fromAccountId = null) : base(userId)
    {
        ChangeSource(accountId, basis, fixedAmount, fromAccountId);
    }

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="accountId">The shared account.</param>
    /// <param name="sharing">How the household shares its costs.</param>
    /// <param name="payers">Who pays in.</param>
    /// <param name="restAccountId">The account the rest moves on to, see <see cref="RestAccountId"/>.</param>
    /// <exception cref="DomainRuleException">The payers or the accounts don't make sense.</exception>
    public PaydayAllocation(Guid userId, Guid accountId, PotSharing sharing, IEnumerable<AllocationPayer> payers,
        Guid? restAccountId = null) : base(userId)
    {
        ShareHouseholdPay(accountId, sharing, payers, restAccountId);
    }

    /// <summary>
    /// The account the money arrives in.
    /// </summary>
    public Guid AccountId { get; private set; }

    /// <summary>
    /// What's shared out.
    /// </summary>
    public AllocationBasis Basis { get; private set; }

    /// <summary>
    /// The amount moved in each payday, for <see cref="AllocationBasis.FixedAmount"/>, otherwise null.
    /// </summary>
    public decimal? FixedAmount { get; private set; }

    /// <summary>
    /// The account the money is moved in from, for <see cref="AllocationBasis.MovedIn"/>, otherwise null.
    /// </summary>
    public Guid? FromAccountId { get; private set; }

    /// <summary>
    /// The account everything but what the shared account's own bills need moves on to, for
    /// <see cref="AllocationBasis.HouseholdPay"/>. The other lines are paid from it. Null when they're paid from the
    /// shared account itself.
    /// </summary>
    public Guid? RestAccountId { get; private set; }

    /// <summary>
    /// How the household shares its costs, for <see cref="AllocationBasis.HouseholdPay"/>, otherwise null.
    /// </summary>
    public PotSharing? Sharing { get; private set; }

    /// <summary>
    /// Who pays into the shared account, for <see cref="AllocationBasis.HouseholdPay"/>, otherwise empty.
    /// </summary>
    public IReadOnlyList<AllocationPayer> Payers => _payers.AsReadOnly();

    /// <summary>
    /// Whether those of <see cref="Payers"/> who are linked users can see it, never change it.
    /// </summary>
    public bool IsShownToPayers { get; private set; }

    /// <summary>
    /// The lines, in the order they're filled.
    /// </summary>
    public IReadOnlyList<AllocationLine> Lines => _lines.AsReadOnly();

    /// <summary>
    /// Changes where the money arrives and what's shared out.
    /// </summary>
    /// <param name="accountId">The account the money arrives in.</param>
    /// <param name="basis">What's shared out.</param>
    /// <param name="fixedAmount">The amount for <see cref="AllocationBasis.FixedAmount"/>, ignored otherwise.</param>
    /// <param name="fromAccountId">The account the money is moved in from, for <see cref="AllocationBasis.MovedIn"/>,
    /// ignored otherwise.</param>
    /// <exception cref="DomainRuleException">A fixed amount isn't more than 0, or money moved in has no other account
    /// to come from.</exception>
    public void ChangeSource(Guid accountId, AllocationBasis basis, decimal? fixedAmount,
        Guid? fromAccountId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accountId, Guid.Empty);

        if (!Enum.IsDefined(basis))
        {
            throw new ArgumentOutOfRangeException(nameof(basis), basis, "Not a basis");
        }

        if (basis == AllocationBasis.HouseholdPay)
        {
            throw new DomainRuleException("Say who pays in and how it's shared");
        }

        if (basis == AllocationBasis.FixedAmount && fixedAmount is not > 0)
        {
            throw new DomainRuleException("A fixed amount must be more than 0");
        }

        bool movedInFromElsewhere = fromAccountId is { } from && from != Guid.Empty && from != accountId;

        if (basis == AllocationBasis.MovedIn && !movedInFromElsewhere)
        {
            throw new DomainRuleException("Choose another account the money is moved in from");
        }

        AccountId = accountId;
        Basis = basis;
        FixedAmount = null;
        FromAccountId = null;
        RestAccountId = null;
        Sharing = null;
        IsShownToPayers = false;
        _payers.Clear();

        if (basis == AllocationBasis.FixedAmount)
        {
            FixedAmount = fixedAmount;
        }

        if (basis == AllocationBasis.MovedIn)
        {
            FromAccountId = fromAccountId;
        }
    }

    /// <summary>
    /// Has the household's pay shared out, each person paying into one shared account the lines are filled from.
    /// </summary>
    /// <param name="accountId">The shared account.</param>
    /// <param name="sharing">How the household shares its costs.</param>
    /// <param name="payers">Who pays in.</param>
    /// <param name="restAccountId">The account the rest moves on to, see <see cref="RestAccountId"/>.</param>
    /// <exception cref="DomainRuleException">Nobody pays in, someone's there twice, an amount kept is less than 0, or
    /// the rest moves on to the shared account itself.</exception>
    public void ShareHouseholdPay(Guid accountId, PotSharing sharing, IEnumerable<AllocationPayer> payers,
        Guid? restAccountId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accountId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(payers);

        if (!Enum.IsDefined(sharing))
        {
            throw new ArgumentOutOfRangeException(nameof(sharing), sharing, "Not a way to share");
        }

        List<AllocationPayer> replacing = [.. payers];

        if (replacing.Count == 0)
        {
            throw new DomainRuleException("Choose who pays in");
        }

        if (replacing.DistinctBy(static x => x.MemberId).Count() != replacing.Count)
        {
            throw new DomainRuleException("Each person can only be there once");
        }

        if (replacing.Exists(static x => x.Kept < 0))
        {
            throw new DomainRuleException("An amount kept must be 0 or more");
        }

        if (restAccountId == accountId || restAccountId == Guid.Empty)
        {
            throw new DomainRuleException("Choose another account to move the rest on to");
        }

        AccountId = accountId;
        Basis = AllocationBasis.HouseholdPay;
        FixedAmount = null;
        FromAccountId = null;
        RestAccountId = restAccountId;
        Sharing = sharing;
        _payers.Clear();
        _payers.AddRange(replacing);
    }

    /// <summary>
    /// Lets those who pay in see it, or stops them.
    /// </summary>
    /// <param name="shown">Whether they can see it.</param>
    /// <exception cref="DomainRuleException">It isn't the household's pay, so nobody else pays in.</exception>
    public void ShowToPayers(bool shown)
    {
        if (shown && Basis != AllocationBasis.HouseholdPay)
        {
            throw new DomainRuleException("Only the household's allocation can be shown to others");
        }

        IsShownToPayers = shown;
    }

    /// <summary>
    /// Takes someone who's left the household out of those who pay in.
    /// </summary>
    /// <param name="memberId">The household member.</param>
    /// <returns>Whether they were there.</returns>
    public bool RemovePayer(Guid memberId) => _payers.RemoveAll(x => x.MemberId == memberId) > 0;

    /// <summary>
    /// Forgets accounts that are gone from those people are paid into. They still pay in, from an account FinTrack
    /// doesn't see.
    /// </summary>
    /// <param name="accountIds">The accounts.</param>
    /// <returns>Whether anyone was paid into one.</returns>
    public bool ForgetPayAccounts(IReadOnlyCollection<Guid> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        bool forgot = false;

        for (int i = 0; i < _payers.Count; i++)
        {
            if (_payers[i].AccountId is { } accountId && accountIds.Contains(accountId))
            {
                _payers[i] = _payers[i] with { AccountId = null };
                forgot = true;
            }
        }

        return forgot;
    }

    /// <summary>
    /// Forgets the account the rest moves on to when it's gone, so the lines are paid from the shared account.
    /// </summary>
    /// <param name="accountIds">The accounts that are gone.</param>
    /// <returns>Whether it was one of them.</returns>
    public bool ForgetRestAccount(IReadOnlyCollection<Guid> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        if (RestAccountId is not { } restAccountId || !accountIds.Contains(restAccountId))
        {
            return false;
        }

        RestAccountId = null;

        return true;
    }

    /// <summary>
    /// Replaces the lines, in the order given. A new line, one with an empty id, is given its id here.
    /// </summary>
    /// <param name="lines">The new lines.</param>
    /// <exception cref="DomainRuleException">A line doesn't make sense, there's more than one remainder, two lines
    /// share an id, or there are too many.</exception>
    public void ReplaceLines(IEnumerable<AllocationLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        List<AllocationLine> replacing = [.. lines.Select(WithId)];

        if (replacing.Count > MaximumLines)
        {
            throw new DomainRuleException($"An allocation can have at most {MaximumLines} lines");
        }

        if (replacing.Count(static x => x.Kind == AllocationLineKind.Remainder) > 1)
        {
            throw new DomainRuleException("Only one line can take what's left");
        }

        if (replacing.DistinctBy(static x => x.Id).Count() != replacing.Count)
        {
            throw new DomainRuleException("Each line needs its own id");
        }

        foreach (AllocationLine line in replacing)
        {
            EnsureMakesSense(line);
        }

        _lines.Clear();
        _lines.AddRange(replacing);
    }

    /// <summary>
    /// Has the allocation use <paramref name="intoAccountId"/> wherever it used
    /// <paramref name="mergedAccountId"/>, as the merged copy of a joint account is hidden.
    /// </summary>
    /// <param name="mergedAccountId">The account going away.</param>
    /// <param name="intoAccountId">The account taking its place.</param>
    /// <returns>Whether anything changed.</returns>
    public bool MoveAccount(Guid mergedAccountId, Guid intoAccountId)
    {
        bool moved = false;

        if (AccountId == mergedAccountId)
        {
            AccountId = intoAccountId;
            moved = true;
        }

        if (FromAccountId == mergedAccountId)
        {
            FromAccountId = intoAccountId;
            moved = true;
        }

        if (RestAccountId == mergedAccountId)
        {
            RestAccountId = intoAccountId;
            moved = true;
        }

        // Both turned out to be the same joint account
        if (RestAccountId == AccountId)
        {
            RestAccountId = null;
        }

        for (int i = 0; i < _payers.Count; i++)
        {
            if (_payers[i].AccountId == mergedAccountId)
            {
                _payers[i] = _payers[i] with { AccountId = intoAccountId };
                moved = true;
            }
        }

        for (int i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].DestinationAccountId == mergedAccountId)
            {
                _lines[i] = _lines[i] with { DestinationAccountId = intoAccountId };
                moved = true;
            }
        }

        return moved;
    }

    /// <summary>
    /// Takes a deleted asset off the lines whose money went into it. The lines stay, going elsewhere as before.
    /// </summary>
    /// <param name="assetId">The asset.</param>
    /// <returns>Whether any line was for it.</returns>
    public bool RemoveDeletedAsset(Guid assetId)
    {
        bool removed = false;

        for (int i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].Kind == AllocationLineKind.Elsewhere && _lines[i].TargetId == assetId)
            {
                _lines[i] = _lines[i] with { TargetId = null };
                removed = true;
            }
        }

        return removed;
    }

    /// <summary>
    /// <paramref name="line"/>, given an id ordered by when it was made when it's new.
    /// </summary>
    /// <param name="line">The line.</param>
    private static AllocationLine WithId(AllocationLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (line.Id != Guid.Empty)
        {
            return line;
        }

        return line with { Id = Guid.CreateVersion7() };
    }

    /// <summary>
    /// Checks one line holds what its kind, destination and amount need.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="DomainRuleException">It doesn't.</exception>
    private static void EnsureMakesSense(AllocationLine line)
    {
        if (!Enum.IsDefined(line.Kind) || !Enum.IsDefined(line.Destination) ||
            !Enum.IsDefined(line.Amount))
        {
            throw new DomainRuleException("A line needs a kind, a destination and an amount");
        }

        bool pointsAtSomething = line.Kind is AllocationLineKind.Budget or AllocationLineKind.SavingsGoal
            or AllocationLineKind.Debt;

        if (pointsAtSomething && line.TargetId is null)
        {
            throw new DomainRuleException("Choose what the line is for");
        }

        // Money going elsewhere can be for an asset, e.g. a pension, but needn't be
        bool mayPointAtSomething = pointsAtSomething || line.Kind == AllocationLineKind.Elsewhere;

        if (!mayPointAtSomething && line.TargetId is not null)
        {
            throw new DomainRuleException("Only budget, goal, debt and elsewhere lines are for something");
        }

        if (line.Kind == AllocationLineKind.Elsewhere && string.IsNullOrWhiteSpace(line.Name))
        {
            throw new DomainRuleException("Name where the money goes");
        }

        if (line.Destination == AllocationDestination.Account && line.DestinationAccountId is null)
        {
            throw new DomainRuleException("Choose the account the money goes to");
        }

        if (line.Destination != AllocationDestination.Account && line.DestinationAccountId is not null)
        {
            throw new DomainRuleException("Only a line going to an account names one");
        }

        EnsureAmountMakesSense(line);
    }

    /// <summary>
    /// Checks a line's amount fits its kind.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="DomainRuleException">It doesn't.</exception>
    private static void EnsureAmountMakesSense(AllocationLine line)
    {
        if (line.Kind == AllocationLineKind.Remainder && line.Amount != AllocationAmount.Suggested)
        {
            throw new DomainRuleException("The line taking what's left can't have an amount of its own");
        }

        if (line.Kind == AllocationLineKind.Elsewhere && line.Amount == AllocationAmount.Suggested)
        {
            throw new DomainRuleException("Give an amount or a percentage for money going elsewhere");
        }

        switch (line.Amount)
        {
            case AllocationAmount.Fixed when line.Value is not >= 0:
                throw new DomainRuleException("An amount must be 0 or more");
            case AllocationAmount.Percent when line.Value is not (> 0 and <= 100):
                throw new DomainRuleException("A percentage must be more than 0 and no more than 100");
            case AllocationAmount.Suggested when line.Value is not null:
                throw new DomainRuleException("Only a set amount or a percentage has a value");
        }
    }
}
