using System.Globalization;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One payday's allocation. It holds what each line was meant to get and how far it's got, so later paydays can be
/// compared. Kept up to date while its pay period runs, then left as it ended.
/// </summary>
public sealed class PaydayAllocationMonth : AggregateRoot
{
    private readonly List<AllocationMonthLine> _lines = [];

    /// <summary>
    /// Only for EF Core.
    /// </summary>
    [Obsolete("EF Use Only")]
    private PaydayAllocationMonth()
    {
        Key = string.Empty;
    }

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="payDay">The payday its pay period starts on.</param>
    /// <param name="nextPayDay">The next payday, the day after its pay period ends.</param>
    public PaydayAllocationMonth(Guid userId, DateOnly payDay, DateOnly nextPayDay) : base(userId)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(nextPayDay, payDay);
        PayDay = payDay;
        NextPayDay = nextPayDay;
        Key = KeyFor(payDay);
    }

    /// <summary>
    /// The payday its pay period starts on.
    /// </summary>
    public DateOnly PayDay { get; private set; }

    /// <summary>
    /// The next payday, the day after its pay period ends.
    /// </summary>
    public DateOnly NextPayDay { get; private set; }

    /// <summary>
    /// <see cref="PayDay"/> as text, which finds a user's payday without decrypting every one, see
    /// <see cref="KeyFor"/>.
    /// </summary>
    public string Key { get; private set; }

    /// <summary>
    /// What was shared out.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Whether <see cref="Amount"/> was still expected rather than seen arriving.
    /// </summary>
    public bool IsExpected { get; private set; }

    /// <summary>
    /// Each line, in the allocation's order.
    /// </summary>
    public IReadOnlyList<AllocationMonthLine> Lines => _lines.AsReadOnly();

    /// <summary>
    /// Whether every line is done, seen, ticked off or with nothing to move.
    /// </summary>
    public bool IsDone => _lines.All(static x => x.IsDone);

    /// <summary>
    /// The <see cref="Key"/> of the payday starting on <paramref name="payDay"/>.
    /// </summary>
    /// <param name="payDay">The payday.</param>
    public static string KeyFor(DateOnly payDay) => payDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// The amounts the user set for this payday alone, by line.
    /// </summary>
    public IReadOnlyDictionary<Guid, decimal> AmountsThisMonth() => _lines
        .Where(static x => x.AmountThisMonth is not null)
        .ToDictionary(static x => x.LineId, static x => x.AmountThisMonth!.Value);

    /// <summary>
    /// Takes in the allocation as it's now worked out, keeping how far each line had got unless where its money goes
    /// changed. A line keeping its money where it arrived, or getting nothing, has nothing to move.
    /// </summary>
    /// <param name="result">The allocation worked out for this payday.</param>
    /// <param name="isExpected">Whether the amount is still expected rather than seen arriving.</param>
    /// <returns>Whether anything changed.</returns>
    public bool Refresh(AllocationResult result, bool isExpected)
    {
        ArgumentNullException.ThrowIfNull(result);

        List<AllocationMonthLine> refreshed = [.. result.Lines.Select(Refreshed)];
        bool changed = Amount != result.Amount || IsExpected != isExpected || !refreshed.SequenceEqual(_lines);

        Amount = result.Amount;
        IsExpected = isExpected;
        _lines.Clear();
        _lines.AddRange(refreshed);

        return changed;
    }

    /// <summary>
    /// Ticks off lines still waiting by money seen leaving the account. A line moving money to another account is
    /// ticked by a transfer of its amount to that account, one going off FinTrack by a payment out of its amount.
    /// Each transaction ticks one line at most, the first lines first.
    /// </summary>
    /// <param name="moneyOut">What left the account during the pay period.</param>
    /// <returns>Whether any line was ticked off.</returns>
    public bool TickOffBy(IEnumerable<AllocationMoneyOut> moneyOut)
    {
        ArgumentNullException.ThrowIfNull(moneyOut);

        HashSet<Guid> used = [.. _lines.Where(static x => x.TransactionId is not null)
            .Select(static x => x.TransactionId!.Value)];

        List<AllocationMoneyOut> unused = [.. moneyOut.Where(x => !used.Contains(x.TransactionId))
            .OrderBy(static x => x.On)];

        bool ticked = false;

        for (int i = 0; i < _lines.Count; i++)
        {
            AllocationMonthLine line = _lines[i];

            if (line.Progress != AllocationLineProgress.Waiting || line.KeptOpen)
            {
                continue;
            }

            AllocationMoneyOut? seen = unused.Find(x => TicksOff(line, x));

            if (seen is null)
            {
                continue;
            }

            unused.Remove(seen);

            _lines[i] = line with
            {
                Progress = AllocationLineProgress.Seen, TransactionId = seen.TransactionId, DoneOn = seen.On
            };

            ticked = true;
        }

        return ticked;
    }

    /// <summary>
    /// Ticks a line off by hand.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <param name="on">Today.</param>
    /// <exception cref="DomainRuleException">There's no such line, or nothing to move for it.</exception>
    public void TickOff(Guid lineId, DateOnly on)
    {
        int index = IndexOf(lineId);
        AllocationMonthLine line = _lines[index];

        if (line.Progress == AllocationLineProgress.NothingToMove)
        {
            throw new DomainRuleException("That line has no money to move");
        }

        if (line.IsDone)
        {
            return;
        }

        _lines[index] = line with { Progress = AllocationLineProgress.ByHand, DoneOn = on, KeptOpen = false };
    }

    /// <summary>
    /// Unticks a line, leaving it waiting and no longer ticked off by what's seen, as the user says it isn't done.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <exception cref="DomainRuleException">There's no such line, or nothing to move for it.</exception>
    public void Untick(Guid lineId)
    {
        int index = IndexOf(lineId);
        AllocationMonthLine line = _lines[index];

        if (line.Progress == AllocationLineProgress.NothingToMove)
        {
            throw new DomainRuleException("That line has no money to move");
        }

        _lines[index] = line with
        {
            Progress = AllocationLineProgress.Waiting, TransactionId = null, DoneOn = null, KeptOpen = true
        };
    }

    /// <summary>
    /// Sets an amount for a line for this payday alone, or clears it to use the line's own again.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <param name="amount">The amount, null to clear it.</param>
    /// <exception cref="DomainRuleException">There's no such line, it's the one taking what's left, or the amount is
    /// less than 0.</exception>
    public void ChangeAmountThisMonth(Guid lineId, decimal? amount)
    {
        int index = IndexOf(lineId);
        AllocationMonthLine line = _lines[index];

        if (line.Kind == AllocationLineKind.Remainder)
        {
            throw new DomainRuleException("The line taking what's left can't have an amount of its own");
        }

        if (amount < 0)
        {
            throw new DomainRuleException("An amount must be 0 or more");
        }

        _lines[index] = line with { AmountThisMonth = amount };
    }

    /// <summary>
    /// Has the lines use <paramref name="intoAccountId"/> wherever they used <paramref name="mergedAccountId"/>, as
    /// the merged copy of a joint account is hidden.
    /// </summary>
    /// <param name="mergedAccountId">The account going away.</param>
    /// <param name="intoAccountId">The account taking its place.</param>
    /// <returns>Whether anything changed.</returns>
    public bool MoveAccount(Guid mergedAccountId, Guid intoAccountId)
    {
        bool moved = false;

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
    /// A line as now worked out, keeping what was set and seen for it this payday.
    /// </summary>
    /// <param name="allocated">The line worked out.</param>
    private AllocationMonthLine Refreshed(AllocatedLine allocated)
    {
        AllocationLine line = allocated.Line;
        AllocationMonthLine? before = _lines.Find(x => x.LineId == line.Id);

        AllocationMonthLine fresh = new(line.Id, line.Kind, allocated.Name, line.Destination,
            line.DestinationAccountId, allocated.Given, before?.AmountThisMonth, AllocationLineProgress.Waiting,
            TransactionId: null, DoneOn: null, KeptOpen: false, AssetOf(line));

        if (line.Destination == AllocationDestination.StaysInAccount || allocated.Given == 0)
        {
            return fresh with { Progress = AllocationLineProgress.NothingToMove };
        }

        bool sameDestination = before is not null && before.Destination == line.Destination &&
                               before.DestinationAccountId == line.DestinationAccountId;

        if (!sameDestination)
        {
            return fresh;
        }

        if (before!.Progress is AllocationLineProgress.Seen or AllocationLineProgress.ByHand)
        {
            return fresh with
            {
                Progress = before.Progress, TransactionId = before.TransactionId, DoneOn = before.DoneOn
            };
        }

        return fresh with { KeptOpen = before.KeptOpen };
    }

    /// <summary>
    /// Whether <paramref name="moneyOut"/> moved <paramref name="line"/>'s money.
    /// </summary>
    /// <param name="line">A line waiting.</param>
    /// <param name="moneyOut">Money that left the account.</param>
    private static bool TicksOff(AllocationMonthLine line, AllocationMoneyOut moneyOut)
    {
        if (moneyOut.Amount != line.Given)
        {
            return false;
        }

        if (line.Destination == AllocationDestination.Account)
        {
            return moneyOut.ToAccountId is not null && moneyOut.ToAccountId == line.DestinationAccountId;
        }

        return line.Destination == AllocationDestination.OffFinTrack && moneyOut.ToAccountId is null;
    }

    /// <summary>
    /// This payday's lines tied to <paramref name="assetId"/> whose money was moved into it, seen leaving the account
    /// or ticked off by hand. A line seen by a transaction that's itself linked to the asset is left out, as the
    /// transaction already counts.
    /// </summary>
    /// <param name="assetId">The asset.</param>
    /// <param name="linkedTransactionIds">The transactions linked to the asset.</param>
    public IEnumerable<AllocationMonthLine> LinesInto(Guid assetId, IReadOnlySet<Guid> linkedTransactionIds)
    {
        ArgumentNullException.ThrowIfNull(linkedTransactionIds);

        foreach (AllocationMonthLine line in _lines)
        {
            if (line.AssetId != assetId || !line.WasMoved || line.DoneOn is null || line.Given <= 0)
            {
                continue;
            }

            if (line.TransactionId is { } transactionId && linkedTransactionIds.Contains(transactionId))
            {
                continue;
            }

            yield return line;
        }
    }

    /// <summary>
    /// The asset <paramref name="line"/>'s money goes into, for an elsewhere line tied to one.
    /// </summary>
    /// <param name="line">The line.</param>
    private static Guid? AssetOf(AllocationLine line)
    {
        if (line.Kind != AllocationLineKind.Elsewhere)
        {
            return null;
        }

        return line.TargetId;
    }

    /// <summary>
    /// Where a line is.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <exception cref="DomainRuleException">There's no such line.</exception>
    private int IndexOf(Guid lineId)
    {
        int index = _lines.FindIndex(x => x.LineId == lineId);

        if (index < 0)
        {
            throw new DomainRuleException("This payday has no such line");
        }

        return index;
    }
}
