using FinanceTracker.Contracts.Places;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires the bank's name for the place.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ResetPlace>>]
public class ResetPlaceValidator : AbstractValidator<ResetPlace>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ResetPlaceValidator()
    {
        RuleFor(x => x.BankName).Must(static x => x is not null && x.Any(char.IsLetterOrDigit))
            .WithMessage("Choose a place");
    }
}
