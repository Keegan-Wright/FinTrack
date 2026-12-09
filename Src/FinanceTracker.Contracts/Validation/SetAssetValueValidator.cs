using FinanceTracker.Contracts.Assets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a value of 0 or more and the day it's worth that.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SetAssetValue>>]
public class SetAssetValueValidator : AbstractValidator<SetAssetValue>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SetAssetValueValidator()
    {
        RuleFor(x => x.Value).GreaterThanOrEqualTo(0).WithMessage("Its value can't be less than 0");

        RuleFor(x => x.On).NotEqual(default(DateOnly)).WithMessage("Choose when it was worth that");
    }
}
