using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a known group, or none.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeTagGroup>>]
public class ChangeTagGroupValidator : AbstractValidator<ChangeTagGroup>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeTagGroupValidator()
    {
        RuleFor(x => x.Group).IsInEnum().WithMessage("Choose need, want, savings or none");
    }
}
