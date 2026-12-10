using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.TaxYears;

/// <summary>
/// The allowances the user's tax year is measured against. Settings rather than fixed, as the government changes
/// them, with today's UK figures to start with. One per user, made when first changed.
/// </summary>
public sealed class TaxYearSettings : AggregateRoot
{
    /// <summary>
    /// How much can be paid into ISAs in a tax year, today's UK figure.
    /// </summary>
    public const decimal DefaultIsaAllowance = 20_000m;

    /// <summary>
    /// The Personal Savings Allowance for a basic rate taxpayer, today's UK figure. A higher rate taxpayer's is
    /// £500 and an additional rate taxpayer's £0.
    /// </summary>
    public const decimal DefaultSavingsAllowance = 1_000m;

    [Obsolete("EF Use Only")]
    private TaxYearSettings()
    {
    }

    /// <param name="userId">The user they belong to.</param>
    public TaxYearSettings(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// How much the user can pay into ISAs in a tax year.
    /// </summary>
    public decimal IsaAllowance { get; private set; } = DefaultIsaAllowance;

    /// <summary>
    /// How much savings interest the user can earn in a tax year before tax is due on it, their Personal Savings
    /// Allowance.
    /// </summary>
    public decimal SavingsAllowance { get; private set; } = DefaultSavingsAllowance;

    /// <summary>
    /// Changes both allowances.
    /// </summary>
    /// <param name="isaAllowance">The ISA allowance, 0 or more.</param>
    /// <param name="savingsAllowance">The Personal Savings Allowance, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either is below 0.</exception>
    public void ChangeAllowances(decimal isaAllowance, decimal savingsAllowance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(isaAllowance);
        ArgumentOutOfRangeException.ThrowIfNegative(savingsAllowance);

        IsaAllowance = isaAllowance;
        SavingsAllowance = savingsAllowance;
    }
}
