using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Checks what the user wants to keep at least before it's saved.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeKeepAtLeast>>]
public class ChangeKeepAtLeastValidator : AbstractValidator<ChangeKeepAtLeast>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeKeepAtLeastValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0).WithMessage("An amount must be 0 or more");
    }
}
