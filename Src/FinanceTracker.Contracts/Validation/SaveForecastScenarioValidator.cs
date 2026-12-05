using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a what if being saved to have a name and between 1 and 20 changes, each holding what its kind needs.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveForecastScenario>>]
public class SaveForecastScenarioValidator : AbstractValidator<SaveForecastScenario>
{
    /// <summary>
    /// The longest a name can be.
    /// </summary>
    public const int MaximumNameLength = 100;

    /// <summary>
    /// The most changes a what if can have.
    /// </summary>
    public const int MaximumChanges = 20;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveForecastScenarioValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name the what if")
            .MaximumLength(MaximumNameLength).WithMessage($"A name can be at most {MaximumNameLength} characters");

        RuleFor(x => x.Changes)
            .NotEmpty().WithMessage("Add a change to try")
            .Must(static x => x.Count <= MaximumChanges)
            .WithMessage($"A what if can have at most {MaximumChanges} changes");

        RuleForEach(x => x.Changes).SetValidator(new ScenarioChangeValidator());
    }
}
