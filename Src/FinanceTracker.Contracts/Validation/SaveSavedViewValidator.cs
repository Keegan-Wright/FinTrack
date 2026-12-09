using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name, and a filter link that is one.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveSavedView>>]
public class SaveSavedViewValidator : AbstractValidator<SaveSavedView>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveSavedViewValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Give the view a name")
            .MaximumLength(SaveSavedView.MaxNameLength)
            .WithMessage($"Keep the name to {SaveSavedView.MaxNameLength} characters");

        RuleFor(x => x.Link)
            .NotNull()
            .MaximumLength(SaveSavedView.MaxLinkLength)
            .WithMessage("Those are too many filters to save")
            .Must(static x => string.IsNullOrEmpty(x) || x[0] == '#')
            .WithMessage("Those aren't filters the transactions page has");
    }
}
