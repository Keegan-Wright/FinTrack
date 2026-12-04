using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Checks an amount for one payday's line before it's saved.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangePaydayLineAmount>>]
public class ChangePaydayLineAmountValidator : AbstractValidator<ChangePaydayLineAmount>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangePaydayLineAmountValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0).WithMessage("An amount must be 0 or more");
    }
}
