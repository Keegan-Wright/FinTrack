using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a yearly bill's savings goal to be an existing one or a new one, not both.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveYearlyCostGoal>>]
public class SaveYearlyCostGoalValidator : AbstractValidator<SaveYearlyCostGoal>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveYearlyCostGoalValidator()
    {
        RuleFor(x => x.SavingsGoalId).Null().WithMessage("Choose a goal or make a new one, not both")
            .When(static x => x.CreateSavingsGoal);
    }
}
