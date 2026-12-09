using FinanceTracker.Contracts.Assets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// What <see cref="SaveAssetValidator"/> requires, with a value of 0 or more and the day it's worth that.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<NewAsset>>]
public class NewAssetValidator : AbstractValidator<NewAsset>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public NewAssetValidator()
    {
        Include(new SaveAssetValidator());

        RuleFor(x => x.Value).GreaterThanOrEqualTo(0).WithMessage("Its value can't be less than 0");

        RuleFor(x => x.ValuedOn).NotEqual(default(DateOnly)).WithMessage("Choose when it was worth that");
    }
}
