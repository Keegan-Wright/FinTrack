using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires two different months, when both are given.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<CompareCategories>>]
public class CompareCategoriesValidator : AbstractValidator<CompareCategories>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public CompareCategoriesValidator()
    {
        RuleFor(x => x.AgainstMonth)
            .Must(static (request, against) => !IsSameMonth(request.Month, against))
            .WithMessage("Choose two different months");
    }

    /// <summary>
    /// Whether both are given and in the same month.
    /// </summary>
    private static bool IsSameMonth(DateOnly? month, DateOnly? against)
    {
        if (month is not { } first || against is not { } second)
        {
            return false;
        }

        return first.Year == second.Year && first.Month == second.Month;
    }
}
