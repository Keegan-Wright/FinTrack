using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires at most 20 changes to try, each holding what its kind needs.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<TryWhatIf>>]
public class TryWhatIfValidator : AbstractValidator<TryWhatIf>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public TryWhatIfValidator()
    {
        RuleFor(x => x.Changes)
            .Must(static x => x.Count <= SaveForecastScenarioValidator.MaximumChanges)
            .WithMessage($"A what if can have at most {SaveForecastScenarioValidator.MaximumChanges} changes");

        RuleForEach(x => x.Changes).SetValidator(new ScenarioChangeValidator());
    }
}
