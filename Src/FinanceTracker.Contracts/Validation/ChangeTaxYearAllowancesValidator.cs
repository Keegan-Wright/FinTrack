using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Checks the tax year's allowances before they're saved.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeTaxYearAllowances>>]
public class ChangeTaxYearAllowancesValidator : AbstractValidator<ChangeTaxYearAllowances>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeTaxYearAllowancesValidator()
    {
        RuleFor(x => x.IsaAllowance)
            .GreaterThanOrEqualTo(0).WithMessage("The ISA allowance must be 0 or more");

        RuleFor(x => x.SavingsAllowance)
            .GreaterThanOrEqualTo(0).WithMessage("The savings allowance must be 0 or more");
    }
}
