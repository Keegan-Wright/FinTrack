using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a one-off budget's first and last day in order, any day it counts from to be no later than its first, and
/// a total of 0 or more, see <see cref="SaveBudgetValidator"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<OneOffBudget>>]
public class OneOffBudgetValidator : AbstractValidator<OneOffBudget>
{
    /// <summary>
    /// The earliest day one can start or count from. A day nobody chose is in year 1, and loading transactions looks a
    /// couple of days before the first, which fails that early. 2000 is before any transaction a bank gives.
    /// </summary>
    private static readonly DateOnly EarliestDay = new(2000, 1, 1);

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public OneOffBudgetValidator()
    {
        RuleFor(x => x.StartsOn).GreaterThanOrEqualTo(EarliestDay).WithMessage("Choose its first day");

        RuleFor(x => x.EndsOn)
            .Must(static (oneOff, endsOn) => endsOn >= EarliestDay && endsOn >= oneOff.StartsOn)
            .WithMessage("Choose its last day, on or after the first");

        RuleFor(x => x.CountsFrom)
            .GreaterThanOrEqualTo(EarliestDay).WithMessage("Choose a day in 2000 or later to count from")
            .LessThanOrEqualTo(x => x.StartsOn).WithMessage("It can only count from its first day or earlier");

        RuleFor(x => x.Total).GreaterThanOrEqualTo(0).WithMessage("Total must be 0 or more");
    }
}
