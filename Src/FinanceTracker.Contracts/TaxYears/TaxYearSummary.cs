using System.ComponentModel;

namespace FinanceTracker.Contracts.TaxYears;

/// <summary>
/// A tax year's ISA payments and savings interest, against the user's allowances. Totals only, no tax is worked out.
/// </summary>
public class TaxYearSummary
{
    /// <summary>
    /// The year it starts in, e.g. 2026 for 6 April 2026 to 5 April 2027.
    /// </summary>
    [Description("The year the tax year starts in")]
    public required int StartYear { get; init; }

    /// <summary>
    /// Its first day, 6 April.
    /// </summary>
    [Description("The tax year's first day")]
    public required DateOnly Start { get; init; }

    /// <summary>
    /// Its last day, 5 April.
    /// </summary>
    [Description("The tax year's last day")]
    public required DateOnly End { get; init; }

    /// <summary>
    /// Whether it's the tax year today is in.
    /// </summary>
    [Description("Whether it's the current tax year")]
    public required bool IsCurrent { get; init; }

    /// <summary>
    /// How much the user can pay into ISAs in a tax year.
    /// </summary>
    [Description("The ISA allowance")]
    public required decimal IsaAllowance { get; init; }

    /// <summary>
    /// What was paid into the user's ISAs this tax year.
    /// </summary>
    [Description("What was paid into ISAs")]
    public required decimal IsaPaidIn { get; init; }

    /// <summary>
    /// Each account the user marked as an ISA, with what was paid into it. Empty when none is marked.
    /// </summary>
    [Description("Each ISA with what was paid into it")]
    public required List<TaxYearAccount> IsaAccounts { get; init; }

    /// <summary>
    /// Each of their assets that's an ISA, with what was paid into it. Part of <see cref="IsaPaidIn"/>.
    /// </summary>
    [Description("Each ISA kept as an asset, with what was paid into it")]
    public List<TaxYearIsaAsset> IsaAssets { get; init; } = [];

    /// <summary>
    /// How much savings interest the user can earn before tax is due on it, their Personal Savings Allowance.
    /// </summary>
    [Description("The Personal Savings Allowance")]
    public required decimal SavingsAllowance { get; init; }

    /// <summary>
    /// The savings interest earned this tax year outside ISAs, the user's half of a joint account's.
    /// </summary>
    [Description("Savings interest earned outside ISAs")]
    public required decimal InterestEarned { get; init; }

    /// <summary>
    /// Each account that earned interest counting against the allowance, with how much.
    /// </summary>
    [Description("Each account that earned interest, with how much")]
    public required List<TaxYearAccount> InterestAccounts { get; init; }
}
