namespace FinanceTracker.Contracts.Renewals;

/// <summary>
/// Something with a date to renew by, e.g. car insurance, an MOT or a passport.
/// </summary>
public class Renewal
{
    /// <summary>
    /// Its id.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    public RenewalKind Kind { get; init; }

    /// <summary>
    /// Who it's with, null when not said.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// Its policy or document number, null when not said.
    /// </summary>
    public string? Reference { get; init; }

    /// <summary>
    /// Anything else kept with it, null for nothing.
    /// </summary>
    public string? Notes { get; init; }

    /// <summary>
    /// The date it's next due.
    /// </summary>
    public DateOnly RenewsOn { get; init; }

    /// <summary>
    /// How many months it runs for once renewed.
    /// </summary>
    public int RenewEveryMonths { get; init; }

    /// <summary>
    /// How many days before it's due the user is reminded.
    /// </summary>
    public int RemindDaysBefore { get; init; }

    /// <summary>
    /// Whether it's due soon enough to be reminded of, or past due.
    /// </summary>
    public bool IsDueSoon { get; init; }

    /// <summary>
    /// Whether its date has passed without it being renewed.
    /// </summary>
    public bool IsOverdue { get; init; }

    /// <summary>
    /// The bill that pays for it, null for none.
    /// </summary>
    public Guid? BillId { get; init; }

    /// <summary>
    /// That bill's name, null for none or one the user can't see.
    /// </summary>
    public string? BillName { get; init; }

    /// <summary>
    /// The asset it's for, null for none.
    /// </summary>
    public Guid? AssetId { get; init; }

    /// <summary>
    /// That asset's name, null for none or one the user can't see.
    /// </summary>
    public string? AssetName { get; init; }

    /// <summary>
    /// How many documents are kept with it.
    /// </summary>
    public int DocumentCount { get; init; }

    /// <summary>
    /// The times it was renewed, newest first.
    /// </summary>
    public List<PastRenewal> History { get; init; } = [];

    /// <summary>
    /// The household member it belongs to, null for the household as a whole.
    /// </summary>
    public Guid? BelongsToHouseholdMemberId { get; init; }

    /// <summary>
    /// Who shared it with the user, null for their own.
    /// </summary>
    public string? SharedBy { get; init; }

    /// <summary>
    /// Whether the user can change it, their own or shared with changes allowed.
    /// </summary>
    public bool CanChange { get; init; } = true;

    /// <summary>
    /// Whether it shows in the user's chosen view, false for one Just me leaves out as it belongs to someone else.
    /// Lists still give it, so it can be picked and named.
    /// </summary>
    public bool IsInView { get; init; } = true;
}
