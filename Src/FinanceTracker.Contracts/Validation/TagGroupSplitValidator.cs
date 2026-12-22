using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires each share from 0 to 100, adding up to 100.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<TagGroupSplit>>]
public class TagGroupSplitValidator : AbstractValidator<TagGroupSplit>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public TagGroupSplitValidator()
    {
        RuleFor(x => x.Needs).InclusiveBetween(0, 100).WithMessage("Between 0 and 100");
        RuleFor(x => x.Wants).InclusiveBetween(0, 100).WithMessage("Between 0 and 100");
        RuleFor(x => x.Savings).InclusiveBetween(0, 100).WithMessage("Between 0 and 100");

        RuleFor(x => x)
            .Must(static x => x.Needs + x.Wants + x.Savings == 100)
            .WithName("Split")
            .WithMessage("The three must add up to 100");
    }
}
