using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires the amount paid in from elsewhere to be 0 or more.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeIsaPaidElsewhere>>]
public class ChangeIsaPaidElsewhereValidator : AbstractValidator<ChangeIsaPaidElsewhere>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeIsaPaidElsewhereValidator() =>
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).WithMessage("The amount must be 0 or more");
}
