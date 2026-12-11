using FinanceTracker.Contracts.Search;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a search, short enough to keep.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<RememberSearch>>]
public class RememberSearchValidator : AbstractValidator<RememberSearch>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public RememberSearchValidator()
    {
        RuleFor(x => x.Search)
            .NotEmpty().WithMessage("Say what was searched for")
            .MaximumLength(RememberSearch.MaxLength)
            .WithMessage($"Keep a search to {RememberSearch.MaxLength} characters");
    }
}
