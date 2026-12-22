using FinanceTracker.Contracts.Places;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires the place and a name with letters or numbers in, no longer than
/// <see cref="RenamePlace.MaxNameLength"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<RenamePlace>>]
public class RenamePlaceValidator : AbstractValidator<RenamePlace>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public RenamePlaceValidator()
    {
        RuleFor(x => x.Place).Must(HasLetterOrDigit).WithMessage("Choose a place");

        RuleFor(x => x.Name).Must(HasLetterOrDigit).WithMessage("Enter a name with letters or numbers in")
            .MaximumLength(RenamePlace.MaxNameLength)
            .WithMessage($"Use {RenamePlace.MaxNameLength} characters or fewer");
    }

    /// <summary>
    /// Whether the text has a letter or digit in.
    /// </summary>
    private static bool HasLetterOrDigit(string? text) => text is not null && text.Any(char.IsLetterOrDigit);
}
