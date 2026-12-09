using System.ComponentModel;

namespace FinanceTracker.Contracts.TaxYears;

/// <summary>
/// One account's part of a <see cref="TaxYearSummary"/>.
/// </summary>
public class TaxYearAccount
{
    /// <summary>
    /// The account.
    /// </summary>
    [Description("The account's id")]
    public required Guid AccountId { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    [Description("The account's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What was paid in, or the interest earned, this tax year.
    /// </summary>
    [Description("The amount this tax year")]
    public required decimal Amount { get; init; }

    /// <summary>
    /// Whether it's a joint account, whose interest counts half.
    /// </summary>
    [Description("Whether it's a joint account, whose interest counts half")]
    public bool IsJoint { get; init; }
}
