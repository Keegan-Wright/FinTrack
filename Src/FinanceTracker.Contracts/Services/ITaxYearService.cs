using FinanceTracker.Contracts.TaxYears;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's tax year. What they paid into ISAs and the savings interest they earned, against their
/// allowances, from their own accounts and their joint ones.
/// </summary>
public interface ITaxYearService
{
    /// <summary>
    /// The tax year starting in <paramref name="startYear"/>, or the one today is in.
    /// </summary>
    /// <param name="startYear">The year it starts in, null for the current tax year.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentOutOfRangeException">It starts after the current tax year.</exception>
    Task<TaxYearSummary> GetTaxYearAsync(int? startYear, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the allowances, giving the tax year starting in <paramref name="startYear"/> measured against them.
    /// Validate the change with <see cref="Validation.ChangeTaxYearAllowancesValidator"/> first.
    /// </summary>
    /// <param name="change">The allowances.</param>
    /// <param name="startYear">The year the tax year to give starts in, null for the current one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<TaxYearSummary> ChangeAllowancesAsync(ChangeTaxYearAllowances change, int? startYear,
        CancellationToken cancellationToken);
}
