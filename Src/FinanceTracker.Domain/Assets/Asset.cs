using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Assets;

/// <summary>
/// Something the user owns that FinTrack can't sync, e.g. their home or a pension, counted in their net worth at the
/// values they type in. Each value holds from its day until the next, so its history is a list of values rather than
/// transactions.
/// </summary>
public sealed class Asset : AggregateRoot, IBelongsToHouseholdMember
{
    /// <summary>
    /// How many months between reminders to update its value, unless the user says.
    /// </summary>
    public const int DefaultRemindEveryMonths = 3;

    /// <summary>
    /// The most months between reminders.
    /// </summary>
    public const int MaxRemindEveryMonths = 24;

    private readonly List<AssetValue> _values = [];
    private readonly List<IsaPaidElsewhere> _isaPaidElsewhere = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private Asset()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="name">What the user calls it.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="value">What it's worth on <paramref name="on"/>, 0 or more.</param>
    /// <param name="on">The day it's worth that, the first in its history.</param>
    /// <param name="remindEveryMonths">How many months between reminders to update its value, null for none.</param>
    /// <exception cref="ArgumentException">The name is blank, the value is negative or the reminder is outside 1 to
    /// <see cref="MaxRemindEveryMonths"/> months.</exception>
    public Asset(Guid userId, string name, AssetKind kind, decimal value, DateOnly on, int? remindEveryMonths)
        : base(userId)
    {
        Rename(name);
        ChangeKind(kind);
        ChangeReminder(remindEveryMonths);
        SetValue(on, value);
    }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// What it is.
    /// </summary>
    public AssetKind Kind { get; private set; }

    /// <summary>
    /// How many months after its latest value the user is reminded to update it, null for no reminder.
    /// </summary>
    public int? RemindEveryMonths { get; private set; }

    /// <summary>
    /// True when the user says it's an ISA, null otherwise. Stored as null rather than false, as the row's integrity
    /// tag leaves nulls out.
    /// </summary>
    public bool? IsaChosen { get; private set; }

    /// <summary>
    /// Whether the user says it's an ISA, e.g. a stocks and shares ISA their bank can't share, so money paid into it
    /// counts against their ISA allowance.
    /// </summary>
    public bool IsIsa => IsaChosen == true;

    /// <summary>
    /// What the user says they paid into it from elsewhere, one amount per tax year, see
    /// <see cref="FinanceTracker.Domain.Assets.IsaPaidElsewhere"/>.
    /// </summary>
    public IReadOnlyList<IsaPaidElsewhere> IsaPaidElsewhere => _isaPaidElsewhere.AsReadOnly();

    /// <summary>
    /// Its values, oldest first, one per day.
    /// </summary>
    public IReadOnlyList<AssetValue> Values => _values.AsReadOnly();

    /// <summary>
    /// Its latest value.
    /// </summary>
    public AssetValue Latest => _values[^1];

    /// <summary>
    /// The day it was first valued, from when it counts in net worth.
    /// </summary>
    public DateOnly ValuedFrom => _values[0].On;

    /// <inheritdoc/>
    public Guid? BelongsToHouseholdMemberId { get; private set; }

    /// <summary>
    /// The day the user got it, from when its running costs count in its total. Null to count from the day it was
    /// added.
    /// </summary>
    public DateOnly? OwnedSince { get; private set; }

    /// <summary>
    /// What's added to it each month without going through the user's bank, such as pension contributions taken from
    /// pay, an employer's part included. Null for none.
    /// </summary>
    public decimal? AddedEachMonth { get; private set; }

    /// <summary>
    /// The day the user is next reminded to update its value, null with no reminder.
    /// </summary>
    public DateOnly? UpdateDueOn
    {
        get
        {
            if (RemindEveryMonths is not { } months)
            {
                return null;
            }

            return Latest.On.AddMonths(months);
        }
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
    /// Changes what it is.
    /// </summary>
    /// <param name="kind">What it is.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> isn't a kind.</exception>
    public void ChangeKind(AssetKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of asset.");
        }

        Kind = kind;

        // A home or a pension can't be an ISA, so it stops being one
        if (!CanBeIsa(kind))
        {
            IsaChosen = null;
        }
    }

    /// <summary>
    /// Whether an asset of <paramref name="kind"/> can be an ISA. ISAs hold cash or investments, never a home or a
    /// pension.
    /// </summary>
    /// <param name="kind">What it is.</param>
    public static bool CanBeIsa(AssetKind kind) => kind is AssetKind.Investments or AssetKind.Cash;

    /// <summary>
    /// Says whether it's an ISA.
    /// </summary>
    /// <param name="isIsa">Whether it's an ISA.</param>
    /// <exception cref="DomainRuleException">It's said to be an ISA but isn't cash or investments.</exception>
    public void ChooseIsa(bool isIsa)
    {
        if (isIsa && !CanBeIsa(Kind))
        {
            throw new DomainRuleException("Only cash or investments can be an ISA.");
        }

        IsaChosen = null;
        if (isIsa)
        {
            IsaChosen = true;
        }
    }

    /// <summary>
    /// What the user says they paid in from elsewhere in the tax year starting in <paramref name="startYear"/>, 0
    /// for none.
    /// </summary>
    /// <param name="startYear">The year the tax year starts in.</param>
    public decimal IsaPaidElsewhereIn(int startYear) =>
        _isaPaidElsewhere.Find(x => x.StartYear == startYear)?.Amount ?? 0m;

    /// <summary>
    /// Sets what the user paid in from elsewhere in the tax year starting in <paramref name="startYear"/>. 0 takes
    /// it away.
    /// </summary>
    /// <param name="startYear">The year the tax year starts in.</param>
    /// <param name="amount">What was paid in, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is below 0.</exception>
    /// <exception cref="DomainRuleException">It isn't an ISA.</exception>
    public void SetIsaPaidElsewhere(int startYear, decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (!IsIsa)
        {
            throw new DomainRuleException("Only an ISA has money paid in from elsewhere.");
        }

        _isaPaidElsewhere.RemoveAll(x => x.StartYear == startYear);
        if (amount > 0)
        {
            _isaPaidElsewhere.Add(new IsaPaidElsewhere(startYear, amount));
        }
    }

    /// <summary>
    /// Changes the day the user got it, null to count its running costs from the day it was added.
    /// </summary>
    /// <param name="ownedSince">The day, null for none.</param>
    public void ChangeOwnedSince(DateOnly? ownedSince) => OwnedSince = ownedSince;

    /// <summary>
    /// Changes what's added to it each month without going through the user's bank, 0 or null for none.
    /// </summary>
    /// <param name="amount">The amount, null for none.</param>
    public void ChangeAddedEachMonth(decimal? amount)
    {
        if (amount is { } added)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(added);
        }

        AddedEachMonth = amount is 0 ? null : amount;
    }

    /// <summary>
    /// Changes how often the user is reminded to update its value.
    /// </summary>
    /// <param name="remindEveryMonths">How many months after its latest value, null for no reminder.</param>
    /// <exception cref="ArgumentOutOfRangeException">The months are outside 1 to
    /// <see cref="MaxRemindEveryMonths"/>.</exception>
    public void ChangeReminder(int? remindEveryMonths)
    {
        if (remindEveryMonths is { } months)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(months, nameof(remindEveryMonths));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(months, MaxRemindEveryMonths, nameof(remindEveryMonths));
        }

        RemindEveryMonths = remindEveryMonths;
    }

    /// <summary>
    /// Says what it was worth from <paramref name="on"/>, replacing a value already given for that day.
    /// </summary>
    /// <param name="on">The day.</param>
    /// <param name="value">What it was worth, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
    public void SetValue(DateOnly on, decimal value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);

        _values.RemoveAll(x => x.On == on);
        int index = _values.FindIndex(x => x.On > on);
        if (index < 0)
        {
            _values.Add(new AssetValue(on, value));
            return;
        }

        _values.Insert(index, new AssetValue(on, value));
    }

    /// <summary>
    /// Takes the value given for <paramref name="on"/> out of its history, e.g. one typed in by mistake.
    /// </summary>
    /// <param name="on">The value's day.</param>
    /// <returns>Whether there was a value for that day.</returns>
    /// <exception cref="DomainRuleException">It's the only value it has.</exception>
    public bool RemoveValue(DateOnly on)
    {
        if (_values.All(x => x.On != on))
        {
            return false;
        }

        if (_values.Count == 1)
        {
            throw new DomainRuleException("An asset keeps at least one value. Change it, or delete the asset.");
        }

        _values.RemoveAll(x => x.On == on);
        return true;
    }

    /// <summary>
    /// What it was worth at the end of <paramref name="day"/>, its latest value by then. Null before it was first
    /// valued, when it doesn't count.
    /// </summary>
    /// <param name="day">The day.</param>
    public decimal? ValueOn(DateOnly day) => ValueOn(day, []);

    /// <summary>
    /// What it was worth at the end of <paramref name="day"/>. Its latest value by then, with the money linked
    /// transactions moved after that value's day and by <paramref name="day"/>. A value given on a day already counts
    /// what moved that day, and the next value given replaces them all. Null before it was first valued, when it
    /// doesn't count.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="movements">What its linked transactions moved, in any order.</param>
    public decimal? ValueOn(DateOnly day, IReadOnlyCollection<AssetMovement> movements)
    {
        ArgumentNullException.ThrowIfNull(movements);
        AssetValue? latest = _values.LastOrDefault(x => x.On <= day);
        if (latest is null)
        {
            return null;
        }

        decimal moved = movements.Where(x => x.On > latest.On && x.On <= day).Sum(static x => x.Amount);
        return latest.Value + moved;
    }

    /// <summary>
    /// Whether the user should be reminded to update its value on <paramref name="today"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public bool IsUpdateDue(DateOnly today) => UpdateDueOn is { } due && due <= today;

    /// <inheritdoc/>
    public void BelongTo(Guid? householdMemberId) => BelongsToHouseholdMemberId = householdMemberId;
}
