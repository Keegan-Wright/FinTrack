using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// Someone paying into the shared account this payday.
/// </summary>
public class PaydayPerson
{
    /// <summary>
    /// The household member.
    /// </summary>
    [Description("The household member")]
    public Guid MemberId { get; init; }

    /// <summary>
    /// Their name.
    /// </summary>
    [Description("Their name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Whether it's the user looking.
    /// </summary>
    [Description("Whether it's the user")]
    public bool IsYou { get; init; }

    /// <summary>
    /// What they're paid.
    /// </summary>
    [Description("What they're paid")]
    public decimal Income { get; init; }

    /// <summary>
    /// Whether <see cref="Income"/> is expected rather than seen arriving.
    /// </summary>
    [Description("Whether their pay is expected rather than seen")]
    public bool IsExpected { get; init; }

    /// <summary>
    /// What they pay into the shared account.
    /// </summary>
    [Description("What they pay into the shared account")]
    public decimal PaysIn { get; init; }

    /// <summary>
    /// What stays with them.
    /// </summary>
    [Description("What stays with them")]
    public decimal Keeps { get; init; }

    /// <summary>
    /// The bills due this pay period from the account they're paid into, which what they keep has to cover.
    /// </summary>
    [Description("The bills due this pay period from the account they're paid into")]
    public decimal OwnBills { get; init; }

    /// <summary>
    /// The bills making up <see cref="OwnBills"/>, the first due first.
    /// </summary>
    [Description("Each bill due this pay period from the account they're paid into")]
    public List<PaydayBill> OwnBillsDue { get; init; } = [];

    /// <summary>
    /// The name of the account they're paid into, null when FinTrack doesn't see it.
    /// </summary>
    [Description("The name of the account they're paid into")]
    public string? PayAccountName { get; init; }
}
