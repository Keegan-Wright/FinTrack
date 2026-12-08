using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Keeps the average between 1 and 12 months.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<TrendCategories>>]
public class TrendCategoriesValidator : AbstractValidator<TrendCategories>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public TrendCategoriesValidator()
    {
        RuleFor(x => x.AverageMonths)
            .InclusiveBetween(1, TrendCategories.MaxAverageMonths)
            .WithMessage($"Between 1 and {TrendCategories.MaxAverageMonths} months");
    }
}
