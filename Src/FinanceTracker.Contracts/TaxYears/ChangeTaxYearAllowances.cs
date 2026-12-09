using System.ComponentModel;

namespace FinanceTracker.Contracts.TaxYears;

/// <summary>
/// The allowances a tax year is measured against. Validate it with
/// <see cref="Validation.ChangeTaxYearAllowancesValidator"/>.
/// </summary>
public class ChangeTaxYearAllowances
{
    /// <summary>
    /// How much can be paid into ISAs in a tax year.
    /// </summary>
    [Description("The ISA allowance")]
    public decimal IsaAllowance { get; set; }

    /// <summary>
    /// How much savings interest can be earned before tax is due on it, the Personal Savings Allowance.
    /// </summary>
    [Description("The Personal Savings Allowance")]
    public decimal SavingsAllowance { get; set; }
}
