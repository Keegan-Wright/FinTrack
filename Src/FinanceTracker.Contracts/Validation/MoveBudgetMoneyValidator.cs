using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires two different budgets, an amount above 0 and a note of at most <see cref="MostNoteLength"/> characters.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<MoveBudgetMoney>>]
public class MoveBudgetMoneyValidator : AbstractValidator<MoveBudgetMoney>
{
    /// <summary>
    /// The most a note can be.
    /// </summary>
    public const int MostNoteLength = 200;

    /// <summary>
    /// The most that can be moved at once, well beyond any budget.
    /// </summary>
    public const decimal MostAmount = 1_000_000m;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public MoveBudgetMoneyValidator()
    {
        RuleFor(x => x.FromBudgetId).NotEmpty().WithMessage("Choose a budget to move it from");

        RuleFor(x => x.ToBudgetId).NotEmpty().WithMessage("Choose a budget to move it to")
            .NotEqual(static x => x.FromBudgetId).WithMessage("Choose a different budget to move it to");

        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Amount must be above 0")
            .LessThanOrEqualTo(MostAmount).WithMessage("Amount is more than can be moved at once");

        RuleFor(x => x.Note).MaximumLength(MostNoteLength)
            .WithMessage($"Note can be at most {MostNoteLength} characters");
    }
}
