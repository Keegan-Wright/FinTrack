namespace FinanceTracker.Contracts.Renewals;

/// <summary>
/// A renewal as the user adds or changes it.
/// </summary>
public class SaveRenewal
{
    /// <summary>
    /// What the user calls it, e.g. Car insurance.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// What it is.
    /// </summary>
    public RenewalKind Kind { get; set; } = RenewalKind.Insurance;

    /// <summary>
    /// Who it's with, e.g. an insurer, null for not said.
    /// </summary>
    public string? Provider { get; set; }

    /// <summary>
    /// Its policy or document number, null for not said.
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Anything else to keep with it, null for nothing.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// The date it's next due.
    /// </summary>
    public DateOnly RenewsOn { get; set; }

    /// <summary>
    /// How many months it runs for once renewed.
    /// </summary>
    public int RenewEveryMonths { get; set; } = 12;

    /// <summary>
    /// How many days before it's due the user is reminded, 0 for on the day.
    /// </summary>
    public int RemindDaysBefore { get; set; } = 30;

    /// <summary>
    /// The bill that pays for it, null for none.
    /// </summary>
    public Guid? BillId { get; set; }

    /// <summary>
    /// The asset it's for, e.g. the car an MOT is for, null for none.
    /// </summary>
    public Guid? AssetId { get; set; }

    /// <summary>
    /// The household member it belongs to, null for the household as a whole.
    /// </summary>
    public Guid? BelongsToHouseholdMemberId { get; set; }
}
