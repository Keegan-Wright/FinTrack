using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SavingsGoals;

namespace FinanceTracker.Domain.Bills;

/// <summary>
/// A regular payment out of an account, e.g. rent by standing order or a card subscription, due every
/// <see cref="Frequency"/> from <see cref="StartsOn"/>.
/// </summary>
/// <remarks>
/// Its expected amount is kept per period from when each one was set, see <see cref="ChangeAmount"/>, so past periods
/// keep the price they had. Which transactions paid it is kept on each <see cref="BankTransaction.BillPayment"/>, and
/// how each period stands is never stored, <see cref="BillCalculator"/> works it out.
/// </remarks>
public sealed class Bill : AggregateRoot, IBelongsToHouseholdMember
{
    /// <summary>
    /// How far a payment can be from the expected amount and still count as paid, unless the user sets another.
    /// </summary>
    public const decimal DefaultTolerancePercent = 5;

    private readonly List<BillAmount> _amounts = [];
    private readonly List<BillPriceChange> _priceChanges = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private Bill()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="accountId">The account it's paid from.</param>
    /// <param name="name">What the user calls it.</param>
    /// <param name="payee">Who it's paid to as the bank names them, what payments are matched on.</param>
    /// <param name="frequency">How often it's due.</param>
    /// <param name="expectedAmount">What it's expected to cost from <paramref name="startsOn"/>.</param>
    /// <param name="startsOn">Its first due date, nothing is due before.</param>
    /// <param name="source">Where it came from.</param>
    /// <param name="sourceId">The <see cref="StandingOrder"/> or <see cref="DirectDebit"/> it was seeded from, null
    /// for the other sources.</param>
    /// <exception cref="ArgumentException">The expected amount isn't more than 0, or <paramref name="sourceId"/>
    /// doesn't fit <paramref name="source"/>.</exception>
    public Bill(Guid userId, Guid accountId, string name, string payee, BillFrequency frequency,
        decimal expectedAmount, DateOnly startsOn, BillSource source, Guid? sourceId = null) : base(userId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accountId, Guid.Empty);

        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown bill source.");
        }

        bool fromSync = source is BillSource.StandingOrder or BillSource.DirectDebit;

        if (fromSync != sourceId is not null)
        {
            throw new ArgumentException("Only a bill from a standing order or direct debit links to its source.",
                nameof(sourceId));
        }

        AccountId = accountId;
        Source = source;
        SourceId = sourceId;
        StartsOn = startsOn;
        TolerancePercent = DefaultTolerancePercent;
        Rename(name);
        ChangePayee(payee);
        Reschedule(frequency, startsOn);
        ChangeAmount(expectedAmount, startsOn);
    }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// The account it's paid from.
    /// </summary>
    public Guid AccountId { get; private set; }

    /// <summary>
    /// Who it's paid to as the bank names them, what payments are matched on.
    /// </summary>
    public string Payee { get; private set; }

    /// <summary>
    /// Where it came from.
    /// </summary>
    public BillSource Source { get; private set; }

    /// <summary>
    /// The <see cref="StandingOrder"/> or <see cref="DirectDebit"/> it was seeded from, null for the other sources.
    /// A sync replaces those wholesale, so when it no longer exists the bill has ended, see <see cref="End"/>.
    /// </summary>
    public Guid? SourceId { get; private set; }

    /// <summary>
    /// How often it's due.
    /// </summary>
    public BillFrequency Frequency { get; private set; }

    /// <summary>
    /// The first due date, nothing is due before.
    /// </summary>
    public DateOnly StartsOn { get; private set; }

    /// <summary>
    /// One due date the others are counted from, every <see cref="Frequency"/> either side. Counted from each time
    /// rather than step by step, so a monthly bill due on the 31st is due on the 30th in short months and back on the
    /// 31st after.
    /// </summary>
    public DateOnly Anchor { get; private set; }

    /// <summary>
    /// The last day it could be due, null while it runs.
    /// </summary>
    public DateOnly? EndedOn { get; private set; }

    /// <summary>
    /// Whether it has ended, see <see cref="EndedOn"/>.
    /// </summary>
    public bool HasEnded => EndedOn is not null;

    /// <summary>
    /// Whether the user ended it, which a sync never undoes, see <see cref="Reopen"/>.
    /// </summary>
    public bool EndedByUser { get; private set; }

    /// <summary>
    /// How far a period's payment can be from the expected amount, as a percentage of it, and still count as paid.
    /// </summary>
    public decimal TolerancePercent { get; private set; }

    /// <summary>
    /// Its expected amounts oldest first, each applying from its day until the next.
    /// </summary>
    public IReadOnlyList<BillAmount> Amounts => _amounts.AsReadOnly();

    /// <summary>
    /// What it's expected to cost now.
    /// </summary>
    public decimal ExpectedAmount => _amounts[^1].Amount;

    /// <summary>
    /// The times its price changed, oldest first. Kept from what a sync sees, see <see cref="FollowPrice"/> and
    /// <see cref="FollowBankAmount"/>, and once worked out from its past payments, see
    /// <see cref="RebuildPriceHistory"/>. The user correcting its amount isn't a change.
    /// </summary>
    public IReadOnlyList<BillPriceChange> PriceChanges => _priceChanges.AsReadOnly();

    /// <summary>
    /// Whether its past payments have been gone through for price changes, see <see cref="RebuildPriceHistory"/>.
    /// </summary>
    public bool PriceHistoryRebuilt { get; private set; }

    /// <summary>
    /// The savings goal putting money aside for it, aimed at its next payment, see <see cref="AimGoal"/>. Null for
    /// none.
    /// </summary>
    public Guid? SavingsGoalId { get; private set; }

    /// <summary>
    /// The asset it's a running cost of, e.g. a car's insurance. Its payments count as the asset's costs unless a
    /// payment says otherwise. Null for none.
    /// </summary>
    public Guid? AssetId { get; private set; }

    /// <summary>
    /// The day a free trial ends and it starts costing, null for none.
    /// </summary>
    public DateOnly? TrialEndsOn { get; private set; }

    /// <summary>
    /// The day its contract or deal ends, to shop around before it rolls onto a worse rate, null for none.
    /// </summary>
    public DateOnly? ContractEndsOn { get; private set; }

    /// <inheritdoc/>
    public Guid? BelongsToHouseholdMemberId { get; private set; }

    /// <summary>
    /// Sets when its free trial and its contract end, each null for none.
    /// </summary>
    /// <param name="trialEndsOn">The day its free trial ends.</param>
    /// <param name="contractEndsOn">The day its contract or deal ends.</param>
    public void ChangeEndDates(DateOnly? trialEndsOn, DateOnly? contractEndsOn)
    {
        TrialEndsOn = trialEndsOn;
        ContractEndsOn = contractEndsOn;
    }

    /// <summary>
    /// Changes what the user calls it.
    /// </summary>
    /// <param name="name">The new name, trimmed.</param>
    [MemberNotNull(nameof(Name))]
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    /// <summary>
    /// Changes who it's paid to. Payments are matched on this.
    /// </summary>
    /// <param name="payee">The payee as the bank names them, trimmed.</param>
    [MemberNotNull(nameof(Payee))]
    public void ChangePayee(string payee)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payee);
        Payee = payee.Trim();
    }

    /// <summary>
    /// Moves it to be paid from another account.
    /// </summary>
    /// <param name="accountId">The account it's paid from now.</param>
    public void MoveToAccount(Guid accountId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accountId, Guid.Empty);
        AccountId = accountId;
    }

    /// <summary>
    /// Changes how often it's due, counted from <paramref name="anchor"/>. Past periods are worked out on the new
    /// schedule too, the payments that paid them stay linked.
    /// </summary>
    /// <param name="frequency">How often it's due now.</param>
    /// <param name="anchor">Any due date, e.g. the next one a standing order reports.</param>
    public void Reschedule(BillFrequency frequency, DateOnly anchor)
    {
        if (!Enum.IsDefined(frequency))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Unknown bill frequency.");
        }

        Frequency = frequency;
        Anchor = anchor;
    }

    /// <summary>
    /// Changes how far a payment can be from the expected amount and still count as paid.
    /// </summary>
    /// <param name="percent">The tolerance as a percentage of the expected amount.</param>
    /// <exception cref="ArgumentOutOfRangeException">The percentage is negative or over 100.</exception>
    public void ChangeTolerance(decimal percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        TolerancePercent = percent;
    }

    /// <summary>
    /// Sets the expected amount from <paramref name="from"/> onwards, replacing any set for that day or later. Periods
    /// due before keep theirs.
    /// </summary>
    /// <param name="amount">What it's expected to cost, more than 0.</param>
    /// <param name="from">The first due date it applies to.</param>
    /// <returns>Whether the expected amount changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount isn't more than 0.</exception>
    public bool ChangeAmount(decimal amount, DateOnly from)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        if (_amounts.Count > 0 && ExpectedOn(from) == amount && !_amounts.Exists(x => x.From > from))
        {
            return false;
        }

        _amounts.RemoveAll(x => x.From >= from);
        _amounts.Add(new BillAmount(from, amount));
        _amounts.Sort(static (left, right) => left.From.CompareTo(right.From));

        return true;
    }

    /// <summary>
    /// What a period due on <paramref name="due"/> is expected to cost. Before the first amount, the first.
    /// </summary>
    /// <param name="due">The period's due date.</param>
    public decimal ExpectedOn(DateOnly due)
    {
        BillAmount? amount = _amounts.LastOrDefault(x => x.From <= due);

        return (amount ?? _amounts[0]).Amount;
    }

    /// <summary>
    /// Whether paying <paramref name="paid"/> for the period due on <paramref name="due"/> is within
    /// <see cref="TolerancePercent"/> of what was expected.
    /// </summary>
    /// <param name="paid">What was paid.</param>
    /// <param name="due">The period's due date.</param>
    public bool IsExpected(decimal paid, DateOnly due)
    {
        decimal expected = ExpectedOn(due);

        return Math.Abs(paid - expected) <= expected * TolerancePercent / 100;
    }

    /// <summary>
    /// Follows a price change, the price having changed when <paramref name="latest"/>, its latest paid period, was
    /// paid outside the tolerance. The new amount applies from the day after that period's due date, so the period
    /// itself still shows <see cref="BillState.Changed"/> and the next one expects the new price.
    /// </summary>
    /// <param name="latest">Its latest paid period.</param>
    /// <returns>Whether the expected amount changed.</returns>
    public bool FollowPrice(BillPeriod latest)
    {
        ArgumentNullException.ThrowIfNull(latest);

        if (latest.State != BillState.Changed || latest.Paid <= 0)
        {
            return false;
        }

        decimal before = ExpectedOn(latest.Due);

        if (!ChangeAmount(latest.Paid, latest.Due.AddDays(1)))
        {
            return false;
        }

        RecordPriceChange(new BillPriceChange(latest.PaidOn ?? latest.Due, before, latest.Paid, false));

        return true;
    }

    /// <summary>
    /// Follows the amount the bank says its next payment will be, from that payment on, e.g. a standing order's. A new
    /// amount is kept as a price change.
    /// </summary>
    /// <param name="amount">What the bank says it'll cost, more than 0.</param>
    /// <param name="from">The day the bank says it's next paid.</param>
    /// <returns>Whether the expected amount changed.</returns>
    public bool FollowBankAmount(decimal amount, DateOnly from)
    {
        decimal before = ExpectedOn(from);

        if (!ChangeAmount(amount, from))
        {
            return false;
        }

        if (before != amount)
        {
            RecordPriceChange(new BillPriceChange(from, before, amount, false));
        }

        return true;
    }

    /// <summary>
    /// Adds the price changes worked out from its past payments, once, see <see cref="BillPriceHistory"/>. Those
    /// already kept stay, and one to a price already kept is kept once, on its earlier day.
    /// </summary>
    /// <param name="changes">The changes worked out.</param>
    /// <returns>Whether it hadn't been rebuilt before.</returns>
    public bool RebuildPriceHistory(IEnumerable<BillPriceChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if (PriceHistoryRebuilt)
        {
            return false;
        }

        foreach (BillPriceChange change in changes)
        {
            RecordPriceChange(change);
        }

        PriceHistoryRebuilt = true;

        return true;
    }

    /// <summary>
    /// Takes back the price changes no payment made, and the expected amounts they set. A change stands when the
    /// period paid on its day paid its new price. One that didn't came from payments added up wrongly, e.g. those made
    /// before the bill started counted into its first period. Changes with no period paid on their day, such as a
    /// bank's amount for a coming payment, are left.
    /// </summary>
    /// <param name="periods">Its periods from <see cref="StartsOn"/>.</param>
    /// <returns>Whether any was taken back.</returns>
    public bool ForgetPriceChangesNotPaid(IReadOnlyList<BillPeriod> periods)
    {
        ArgumentNullException.ThrowIfNull(periods);

        bool forgot = false;

        foreach (BillPriceChange change in _priceChanges.ToList())
        {
            BillPeriod? period = periods.FirstOrDefault(x => x.PaidOn == change.On);

            if (period is null || IsSamePrice(period.Paid, change.To))
            {
                continue;
            }

            _priceChanges.Remove(change);
            UndoAmount(change, period.Due.AddDays(1));
            forgot = true;
        }

        return forgot;
    }

    /// <summary>
    /// Puts back what it cost before <paramref name="change"/> where the change set the amount from
    /// <paramref name="from"/>, then drops amounts that repeat the one before them.
    /// </summary>
    /// <param name="change">The change taken back.</param>
    /// <param name="from">The day a followed price applies from, the day after the period's due date.</param>
    private void UndoAmount(BillPriceChange change, DateOnly from)
    {
        int index = _amounts.FindIndex(x => x.From == from && x.Amount == change.To);

        if (index < 0)
        {
            return;
        }

        _amounts[index] = _amounts[index] with { Amount = change.From };

        for (int later = _amounts.Count - 1; later > 0; later--)
        {
            if (_amounts[later].Amount == _amounts[later - 1].Amount)
            {
                _amounts.RemoveAt(later);
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="paid"/> is within <see cref="TolerancePercent"/> of <paramref name="price"/>.
    /// </summary>
    /// <param name="paid">What was paid.</param>
    /// <param name="price">The price.</param>
    private bool IsSamePrice(decimal paid, decimal price) =>
        Math.Abs(paid - price) <= price * TolerancePercent / 100;

    /// <summary>
    /// Keeps a price change in date order. A change to the price the one before it already moved to says nothing new,
    /// e.g. one found in past payments that a sync then sees again, so only the earlier is kept.
    /// </summary>
    /// <param name="change">The change.</param>
    private void RecordPriceChange(BillPriceChange change)
    {
        _priceChanges.Add(change);
        _priceChanges.Sort(static (left, right) => left.On.CompareTo(right.On));

        for (int index = _priceChanges.Count - 1; index > 0; index--)
        {
            if (_priceChanges[index].To == _priceChanges[index - 1].To)
            {
                _priceChanges.RemoveAt(index);
            }
        }
    }

    /// <summary>
    /// Puts money aside for it in <paramref name="goal"/>, aimed at its next payment.
    /// </summary>
    /// <param name="goal">The goal.</param>
    /// <param name="today">Today where the user is.</param>
    /// <exception cref="DomainRuleException">The goal belongs to another user.</exception>
    public void LinkSavingsGoal(SavingsGoal goal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(goal);

        if (goal.UserId != UserId)
        {
            throw new DomainRuleException("A bill can only save in its owner's own goals.");
        }

        SavingsGoalId = goal.Id;
        AimGoal(goal, today);
    }

    /// <summary>
    /// Stops putting money aside for it in a goal. The goal stays as it is.
    /// </summary>
    public void UnlinkSavingsGoal() => SavingsGoalId = null;

    /// <summary>
    /// Makes it a running cost of <paramref name="asset"/>, or of no asset.
    /// </summary>
    /// <param name="asset">The asset, null for none.</param>
    public void CostOf(Asset? asset) => AssetId = asset?.Id;

    /// <summary>
    /// Forgets the asset it's a cost of when that's <paramref name="assetId"/>, which is being deleted.
    /// </summary>
    /// <param name="assetId">The deleted asset.</param>
    /// <returns>Whether it was a cost of it.</returns>
    public bool UnlinkAsset(Guid assetId)
    {
        if (AssetId != assetId)
        {
            return false;
        }

        AssetId = null;

        return true;
    }

    /// <summary>
    /// Aims its goal at its next payment, that payment's amount by its due date. Run each day, so once a payment's
    /// date passes the goal rolls on to the next, as a yearly event's does.
    /// </summary>
    /// <param name="goal">Its savings goal.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns>Whether the goal changed.</returns>
    /// <exception cref="DomainRuleException"><paramref name="goal"/> isn't this bill's.</exception>
    public bool AimGoal(SavingsGoal goal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(goal);

        if (goal.Id != SavingsGoalId)
        {
            throw new DomainRuleException("Only the bill's own goal can be aimed at it.");
        }

        if (NextDue(today) is not { } next)
        {
            return false;
        }

        decimal amount = ExpectedOn(next);
        DateTime by = next.ToDateTime(TimeOnly.MinValue);

        if (goal.Target == amount && goal.TargetDate == by)
        {
            return false;
        }

        goal.SetTarget(amount, by);

        return true;
    }

    /// <summary>
    /// Stops it being due after <paramref name="on"/>, e.g. its standing order was cancelled.
    /// </summary>
    /// <param name="on">The last day it could be due.</param>
    /// <returns>Whether it was running.</returns>
    public bool End(DateOnly on)
    {
        if (HasEnded)
        {
            return false;
        }

        EndedOn = on;

        return true;
    }

    /// <summary>
    /// The user stops it being due after <paramref name="on"/>. Unlike <see cref="End"/>, a sync won't reopen it
    /// while its standing order or direct debit still runs, only <see cref="ReopenByUser"/> does. One that had
    /// already ended keeps the day it ended.
    /// </summary>
    /// <param name="on">The last day it could be due.</param>
    /// <returns>Whether it changed.</returns>
    public bool EndByUser(DateOnly on)
    {
        if (EndedByUser)
        {
            return false;
        }

        EndedOn ??= on;
        EndedByUser = true;

        return true;
    }

    /// <summary>
    /// Makes it due again after <see cref="End"/>, e.g. its standing order restarted. Leaves one the user ended.
    /// </summary>
    /// <returns>Whether it had ended.</returns>
    public bool Reopen()
    {
        if (!HasEnded || EndedByUser)
        {
            return false;
        }

        EndedOn = null;

        return true;
    }

    /// <summary>
    /// The user makes it due again, however it ended. A sync ends it again if its source is gone.
    /// </summary>
    /// <returns>Whether it had ended.</returns>
    public bool ReopenByUser()
    {
        if (!HasEnded)
        {
            return false;
        }

        EndedOn = null;
        EndedByUser = false;

        return true;
    }

    /// <summary>
    /// Its due dates from <paramref name="from"/> to <paramref name="to"/>, both included, between
    /// <see cref="StartsOn"/> and <see cref="EndedOn"/>.
    /// </summary>
    /// <param name="from">The first day to look at.</param>
    /// <param name="to">The last day to look at.</param>
    public IEnumerable<DateOnly> DueDatesBetween(DateOnly from, DateOnly to)
    {
        for (int index = IndexOnOrBefore(from); DueAt(index) <= to; index++)
        {
            DateOnly due = DueAt(index);

            if (due >= from && due >= StartsOn && (EndedOn is null || due <= EndedOn))
            {
                yield return due;
            }
        }
    }

    /// <summary>
    /// Its first due date on or after <paramref name="day"/>, null once it has ended.
    /// </summary>
    /// <param name="day">The day to look from.</param>
    public DateOnly? NextDue(DateOnly day)
    {
        // Nothing is due less often than yearly, so a year and a bit always finds the next one
        foreach (DateOnly due in DueDatesBetween(day, day.AddYears(1).AddDays(1)))
        {
            return due;
        }

        return null;
    }

    /// <summary>
    /// The due date a payment on <paramref name="day"/> is for, the closest, the earlier one when it's halfway. A
    /// payment up to <see cref="BillMatcher.WindowDays"/> before the first due date is for that one. One earlier still
    /// is for a due date before <see cref="StartsOn"/>, which isn't one of its periods, so payments made before it
    /// started aren't added up into its first.
    /// </summary>
    /// <param name="day">The day the payment was made.</param>
    public DateOnly NearestDue(DateOnly day)
    {
        int index = IndexOnOrBefore(day);
        DateOnly before = DueAt(index);
        DateOnly after = DueAt(index + 1);

        DateOnly nearest = before;

        if (after.DayNumber - day.DayNumber < day.DayNumber - before.DayNumber)
        {
            nearest = after;
        }

        if (nearest >= StartsOn)
        {
            return nearest;
        }

        DateOnly first = FirstDue();

        if (first.DayNumber - day.DayNumber <= BillMatcher.WindowDays)
        {
            return first;
        }

        return nearest;
    }

    /// <summary>
    /// The first due date on or after <see cref="StartsOn"/>, which after <see cref="Reschedule"/> may not be the
    /// start itself.
    /// </summary>
    private DateOnly FirstDue()
    {
        int index = IndexOnOrBefore(StartsOn);

        if (DueAt(index) < StartsOn)
        {
            index++;
        }

        return DueAt(index);
    }

    /// <summary>
    /// Counts <paramref name="index"/> periods from <see cref="Anchor"/>, back when negative.
    /// </summary>
    /// <param name="index">How many periods from the anchor.</param>
    private DateOnly DueAt(int index) => Frequency switch
    {
        BillFrequency.Weekly => Anchor.AddDays(7 * index),
        BillFrequency.Fortnightly => Anchor.AddDays(14 * index),
        BillFrequency.FourWeekly => Anchor.AddDays(28 * index),
        BillFrequency.Quarterly => Anchor.AddMonths(3 * index),
        BillFrequency.Yearly => Anchor.AddYears(index),
        _ => Anchor.AddMonths(index)
    };

    /// <summary>
    /// The index of the last due date on or before <paramref name="day"/>, see <see cref="DueAt"/>.
    /// </summary>
    /// <param name="day">The day to look from.</param>
    private int IndexOnOrBefore(DateOnly day)
    {
        int index = (day.DayNumber - Anchor.DayNumber) / ApproximateDays();

        while (DueAt(index) > day)
        {
            index--;
        }

        while (DueAt(index + 1) <= day)
        {
            index++;
        }

        return index;
    }

    /// <summary>
    /// Days in a period near enough to start <see cref="IndexOnOrBefore"/> within one or two of the answer.
    /// </summary>
    private int ApproximateDays() => Frequency switch
    {
        BillFrequency.Weekly => 7,
        BillFrequency.Fortnightly => 14,
        BillFrequency.FourWeekly => 28,
        BillFrequency.Quarterly => 91,
        BillFrequency.Yearly => 365,
        _ => 30
    };

    /// <inheritdoc/>
    public void BelongTo(Guid? householdMemberId) => BelongsToHouseholdMemberId = householdMemberId;
}
