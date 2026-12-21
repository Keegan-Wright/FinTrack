using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name and at least one tag or account, each once. A monthly budget also needs a limit of 0 or more and a
/// rollover mode, and a one-off its days and total, see <see cref="OneOffBudgetValidator"/>. Only a one-off can be
/// saved up for, in an existing goal or a new one, not both.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveBudget>>]
public class SaveBudgetValidator : AbstractValidator<SaveBudget>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveBudgetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");

        RuleFor(x => x.TagIds)
            .Must(static (budget, tagIds) => tagIds.Count > 0 || budget.AccountIds.Count > 0)
            .WithMessage("Choose at least one tag or account");

        RuleFor(x => x.AccountIds)
            .Must(static x => x.Distinct().Count() == x.Count)
            .WithMessage("Each account can only be chosen once");

        RuleFor(x => x.MonthlyLimit).GreaterThanOrEqualTo(0).WithMessage("Limit must be 0 or more")
            .When(static x => x.OneOff is null);

        RuleFor(x => x.RolloverMode).IsInEnum().WithMessage("Choose what carries over")
            .When(static x => x.OneOff is null);

        RuleFor(x => x.OneOff!).SetValidator(new OneOffBudgetValidator())
            .When(static x => x.OneOff is not null);

        RuleFor(x => x.SavingsGoalId)
            .Null().WithMessage("Only a one-off budget can be saved up for")
            .When(static x => x.OneOff is null);

        RuleFor(x => x.SavingsGoalId)
            .Null().WithMessage("Choose a goal or make a new one, not both")
            .When(static x => x.OneOff is not null && x.CreateSavingsGoal);

        RuleFor(x => x.CreateSavingsGoal)
            .Equal(false).WithMessage("Only a one-off budget can be saved up for")
            .When(static x => x.OneOff is null);
    }
}
