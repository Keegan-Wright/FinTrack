using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.PayPeriods;

/// <summary>
/// The user's pay, picked up from their transactions, see <see cref="PayDetector"/>, and the days it came in, which
/// their pay periods run between, see <see cref="Calendar"/>. One per user. Keeps every pay day it has seen, so past
/// periods stay as they were once the transactions are older than a sync looks at.
/// </summary>
public sealed class PaySchedule : AggregateRoot
{
    private readonly List<DateOnly> _payDays = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private PaySchedule()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="pay">The pay to follow.</param>
    public PaySchedule(Guid userId, DetectedPay pay) : base(userId)
    {
        Follow(pay, chosen: false);
    }

    /// <summary>
    /// The account it's paid into.
    /// </summary>
    public Guid AccountId { get; private set; }

    /// <summary>
    /// The payer in upper case letters only, which with <see cref="AccountId"/> says which payments are the pay.
    /// </summary>
    public string Key { get; private set; }

    /// <summary>
    /// The payer as the bank names them.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// The latest pay.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Whether pay comes on a set day or the last working day.
    /// </summary>
    public PayDayRule Rule { get; private set; }

    /// <summary>
    /// The day of the month for <see cref="PayDayRule.DayOfMonth"/>, see <see cref="PayPattern.Day"/>.
    /// </summary>
    public int Day { get; private set; }

    /// <summary>
    /// When pay comes in each month.
    /// </summary>
    public PayPattern Pattern => new(Rule, Day);

    /// <summary>
    /// The days the pay came in where the user is, oldest first.
    /// </summary>
    public IReadOnlyCollection<DateOnly> PayDays => _payDays.AsReadOnly();

    /// <summary>
    /// Whether the user chose this income, so it's kept even when another comes in like pay.
    /// </summary>
    public bool IsChosen { get; private set; }

    /// <summary>
    /// Whether the user turned pay periods off, back to calendar months. It's still followed, so turning them back on
    /// has every pay.
    /// </summary>
    public bool IsOff { get; private set; }

    /// <summary>
    /// The user's periods, from pay to pay, or calendar months while turned off.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public PayCalendar Calendar(DateOnly today)
    {
        if (IsOff)
        {
            return PayCalendar.CalendarMonths;
        }

        return new PayCalendar(Pattern, _payDays, today);
    }

    /// <summary>
    /// The day the pay for <paramref name="period"/> came in, before it starts when the pay came early, or null when it
    /// hasn't come. While pay periods are turned off, it has to have come during it.
    /// </summary>
    /// <param name="period">The period, which can be another person's.</param>
    /// <param name="today">Today where the user is.</param>
    public DateOnly? ArrivedFor(PayPeriod period, DateOnly today)
    {
        if (!IsOff)
        {
            return new PayCalendar(Pattern, _payDays, today).ArrivedFor(period);
        }

        foreach (DateOnly payDay in _payDays)
        {
            if (period.Contains(payDay))
            {
                return payDay;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="pay"/> is this pay, the same payer into the same account.
    /// </summary>
    /// <param name="pay">The pay found.</param>
    public bool IsFor(DetectedPay pay)
    {
        ArgumentNullException.ThrowIfNull(pay);

        return AccountId == pay.AccountId && Key == pay.Key;
    }

    /// <summary>
    /// Takes in what a sync found. This pay goes on being followed while it keeps coming, even when one came at an odd
    /// time and it no longer looks monthly. Once it stops, it moves to the largest found unless the user chose this
    /// one. A chosen pay that stopped is kept, its pattern says when the next is due.
    /// </summary>
    /// <param name="detected">What <see cref="PayDetector.Detect"/> found, largest first.</param>
    /// <param name="received">What came from this pay's payer, see <see cref="PayDetector.ReceivedFrom"/>.</param>
    /// <param name="today">Today where the user is.</param>
    public void Update(IReadOnlyList<DetectedPay> detected, IReadOnlyList<ReceivedPay> received, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(received);

        DetectedPay? same = detected.FirstOrDefault(IsFor);

        if (same is not null)
        {
            Follow(same, IsChosen);
        }

        CatchUp(received, today);

        if (same is null && !IsChosen && detected.Count > 0 && HasStopped(today))
        {
            Follow(detected[0], chosen: false);
        }
    }

    /// <summary>
    /// The user said <paramref name="pay"/> is their pay, which turns pay periods back on.
    /// </summary>
    /// <param name="pay">The income they chose.</param>
    public void Choose(DetectedPay pay)
    {
        Follow(pay, chosen: true);
        IsOff = false;
    }

    /// <summary>
    /// Turns pay periods off, back to calendar months.
    /// </summary>
    public void TurnOff() => IsOff = true;

    /// <summary>
    /// Turns pay periods back on.
    /// </summary>
    public void TurnOn() => IsOff = false;

    /// <summary>
    /// Adds the pays that came since the last one seen, one for each time pay was due. It's the closest to the day it
    /// was due, or once that day comes with nothing near it, one that came early.
    /// </summary>
    /// <param name="received">What came from the payer.</param>
    /// <param name="today">Today where the user is.</param>
    private void CatchUp(IReadOnlyList<ReceivedPay> received, DateOnly today)
    {
        if (_payDays.Count == 0)
        {
            return;
        }

        DateOnly month = new(_payDays[^1].Year, _payDays[^1].Month, 1);

        // A pay can be for the month after the one it came in, so a month more than today's is looked at
        for (DateOnly last = new DateOnly(today.Year, today.Month, 1).AddMonths(1); month <= last;
             month = month.AddMonths(1))
        {
            DateOnly due = Pattern.ExpectedFor(month.Year, month.Month);

            if (due <= _payDays[^1].AddDays(PayCalendar.MatchDays))
            {
                continue;
            }

            if (PayFor(month, due, received, today) is { } pay)
            {
                _payDays.Add(pay.On);
                Amount = pay.Amount;
            }
        }
    }

    /// <summary>
    /// The pay due on <paramref name="due"/> among what came from the payer since the last pay seen, null when none
    /// has. Only those with an amount like the last pay's count.
    /// </summary>
    /// <param name="month">The month it's due in.</param>
    /// <param name="due">The day it's due.</param>
    /// <param name="received">What came from the payer.</param>
    /// <param name="today">Today where the user is.</param>
    private ReceivedPay? PayFor(DateOnly month, DateOnly due, IReadOnlyList<ReceivedPay> received, DateOnly today)
    {
        DateOnly lastSeen = _payDays[^1];

        List<ReceivedPay> since =
            [.. received.Where(x => x.On > lastSeen && PayDetector.IsSimilar(x.Amount, Amount))];

        ReceivedPay? near = since
            .Where(x => Math.Abs(x.On.DayNumber - due.DayNumber) <= PayCalendar.MatchDays)
            .MinBy(x => Math.Abs(x.On.DayNumber - due.DayNumber));

        if (near is not null)
        {
            return near;
        }

        // Before the day it's due, one that came early can't be told from other money from the payer
        if (today < due)
        {
            return null;
        }

        // One that came within days of the pay before was late for that
        DateOnly monthBefore = month.AddMonths(-1);
        DateOnly dueBefore = Pattern.ExpectedFor(monthBefore.Year, monthBefore.Month);
        bool seenThen = Math.Abs(lastSeen.DayNumber - dueBefore.DayNumber) <= PayCalendar.MatchDays;
        DateOnly after = seenThen ? lastSeen : dueBefore.AddDays(PayCalendar.MatchDays);

        return since.Where(x => x.On > after && x.On < due).MaxBy(static x => x.On);
    }

    /// <summary>
    /// Whether the last pay due, leaving time for a late one, never came.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    private bool HasStopped(DateOnly today)
    {
        PayCalendar calendar = new(Pattern, _payDays, today);

        return calendar.ArrivedFor(calendar.Containing(today.AddDays(-PayCalendar.LateDays))) is null;
    }

    /// <summary>
    /// Follows <paramref name="pay"/>, adding its pay days to those seen, or starting again from them when it's
    /// another payer.
    /// </summary>
    /// <param name="pay">The pay to follow.</param>
    /// <param name="chosen">Whether the user chose it.</param>
    [MemberNotNull(nameof(Key), nameof(Name))]
    private void Follow(DetectedPay pay, bool chosen)
    {
        ArgumentNullException.ThrowIfNull(pay);
        ArgumentOutOfRangeException.ThrowIfEqual(pay.AccountId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(pay.Key);

        if (!IsFor(pay))
        {
            _payDays.Clear();
        }

        // One that came early isn't among those found, so what was found can be older than the last seen
        bool isLatest = _payDays.Count == 0 || pay.PayDays.Count == 0 || pay.PayDays[^1] >= _payDays[^1];

        AccountId = pay.AccountId;
        Key = pay.Key;
        Name = pay.Name;
        Rule = pay.Pattern.Rule;
        Day = pay.Pattern.Day;
        IsChosen = chosen;

        if (isLatest)
        {
            Amount = pay.Amount;
        }

        foreach (DateOnly payDay in pay.PayDays.Where(x => !_payDays.Contains(x)))
        {
            _payDays.Add(payDay);
        }

        _payDays.Sort();
    }
}
