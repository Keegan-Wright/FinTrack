using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Renewals;

/// <summary>
/// Something with a date to renew by and often no payment each month, e.g. car insurance, an MOT or a passport. It
/// reminds the user ahead of the date, and moves on to the next date once renewed, keeping the old ones.
/// </summary>
public sealed class Renewal : AggregateRoot, IBelongsToHouseholdMember
{
    /// <summary>
    /// How many months it runs for, unless the user says.
    /// </summary>
    public const int DefaultRenewEveryMonths = 12;

    /// <summary>
    /// The most months it can run for, a passport's 10 years.
    /// </summary>
    public const int MaxRenewEveryMonths = 120;

    /// <summary>
    /// How many days before its date the user is reminded, unless they say.
    /// </summary>
    public const int DefaultRemindDaysBefore = 30;

    /// <summary>
    /// The most days before its date the user can be reminded.
    /// </summary>
    public const int MaxRemindDaysBefore = 365;

    private readonly List<PastRenewal> _history = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private Renewal()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="name">What the user calls it.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="renewsOn">The date it's next due.</param>
    /// <exception cref="ArgumentException">The name is blank or the kind isn't one there is.</exception>
    public Renewal(Guid userId, string name, RenewalKind kind, DateOnly renewsOn)
        : base(userId)
    {
        Rename(name);
        ChangeKind(kind);
        RenewsOn = renewsOn;
        RenewEveryMonths = DefaultRenewEveryMonths;
        RemindDaysBefore = DefaultRemindDaysBefore;
    }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// What it is.
    /// </summary>
    public RenewalKind Kind { get; private set; }

    /// <summary>
    /// Who it's with, e.g. an insurer, null when not said.
    /// </summary>
    public string? Provider { get; private set; }

    /// <summary>
    /// Its policy or document number, null when not said.
    /// </summary>
    public string? Reference { get; private set; }

    /// <summary>
    /// Anything else the user wants kept with it, null for nothing.
    /// </summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// The date it's next due.
    /// </summary>
    public DateOnly RenewsOn { get; private set; }

    /// <summary>
    /// How many months it runs for once renewed.
    /// </summary>
    public int RenewEveryMonths { get; private set; }

    /// <summary>
    /// How many days before <see cref="RenewsOn"/> the user is reminded, 0 for on the day.
    /// </summary>
    public int RemindDaysBefore { get; private set; }

    /// <summary>
    /// The bill that pays for it, null for none. When there is one, only the renewal reminds, not the bill's
    /// contract end too.
    /// </summary>
    public Guid? BillId { get; private set; }

    /// <summary>
    /// The asset it's for, e.g. the car an MOT is for, null for none.
    /// </summary>
    public Guid? AssetId { get; private set; }

    /// <inheritdoc/>
    public Guid? BelongsToHouseholdMemberId { get; private set; }

    /// <summary>
    /// The times it was renewed, oldest first.
    /// </summary>
    public IReadOnlyList<PastRenewal> History => _history.AsReadOnly();

    /// <summary>
    /// The day the user starts being reminded.
    /// </summary>
    public DateOnly RemindFrom => RenewsOn.AddDays(-RemindDaysBefore);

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
    public void ChangeKind(RenewalKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of renewal.");
        }

        Kind = kind;
    }

    /// <summary>
    /// Says who it's with, its reference and any notes, each trimmed, blank for none.
    /// </summary>
    /// <param name="provider">Who it's with.</param>
    /// <param name="reference">Its policy or document number.</param>
    /// <param name="notes">Anything else.</param>
    public void Describe(string? provider, string? reference, string? notes)
    {
        Provider = Trimmed(provider);
        Reference = Trimmed(reference);
        Notes = Trimmed(notes);
    }

    /// <summary>
    /// Changes when it's due, how long it runs and when the user is reminded.
    /// </summary>
    /// <param name="renewsOn">The date it's next due.</param>
    /// <param name="renewEveryMonths">How many months it runs for, 1 to <see cref="MaxRenewEveryMonths"/>.</param>
    /// <param name="remindDaysBefore">How many days before to remind, 0 to <see cref="MaxRemindDaysBefore"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The months or days are out of range.</exception>
    public void Schedule(DateOnly renewsOn, int renewEveryMonths, int remindDaysBefore)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(renewEveryMonths);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(renewEveryMonths, MaxRenewEveryMonths);
        ArgumentOutOfRangeException.ThrowIfNegative(remindDaysBefore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(remindDaysBefore, MaxRemindDaysBefore);

        RenewsOn = renewsOn;
        RenewEveryMonths = renewEveryMonths;
        RemindDaysBefore = remindDaysBefore;
    }

    /// <summary>
    /// Says the bill that pays for it, null for none.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public void PaidBy(Bill? bill) => BillId = bill?.Id;

    /// <summary>
    /// Says the asset it's for, null for none.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public void For(Asset? asset) => AssetId = asset?.Id;

    /// <summary>
    /// Stops it being paid by bill <paramref name="billId"/>, as the bill's being deleted.
    /// </summary>
    /// <param name="billId">The bill.</param>
    /// <returns>Whether it was paid by that bill.</returns>
    public bool UnlinkBill(Guid billId)
    {
        if (BillId != billId)
        {
            return false;
        }

        BillId = null;

        return true;
    }

    /// <summary>
    /// Stops it being for asset <paramref name="assetId"/>, as the asset's being deleted.
    /// </summary>
    /// <param name="assetId">The asset.</param>
    /// <returns>Whether it was for that asset.</returns>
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
    /// Says it was renewed on <paramref name="renewedOn"/>. Its date moves on by <see cref="RenewEveryMonths"/> from
    /// the one it was due, and that date goes into its <see cref="History"/>.
    /// </summary>
    /// <param name="renewedOn">The day it was renewed.</param>
    public void Renew(DateOnly renewedOn)
    {
        _history.Add(new PastRenewal(RenewsOn, renewedOn));
        RenewsOn = RenewsOn.AddMonths(RenewEveryMonths);
    }

    /// <summary>
    /// Whether the user should be reminded on <paramref name="today"/>, from <see cref="RemindFrom"/> until it's
    /// renewed.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public bool IsReminderDue(DateOnly today) => today >= RemindFrom;

    /// <inheritdoc/>
    public void BelongTo(Guid? householdMemberId) => BelongsToHouseholdMemberId = householdMemberId;

    /// <summary>
    /// <paramref name="text"/> trimmed, null when blank.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string? Trimmed(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Trim();
    }
}
