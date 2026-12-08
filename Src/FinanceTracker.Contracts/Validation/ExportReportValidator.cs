using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Keeps a report PDF's choices as the reports page allows them. The trends average between 1 and 12 months, and two
/// different months to compare.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ExportReport>>]
public class ExportReportValidator : AbstractValidator<ExportReport>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ExportReportValidator()
    {
        RuleFor(x => x.AverageMonths)
            .InclusiveBetween(1, TrendCategories.MaxAverageMonths)
            .WithMessage($"Between 1 and {TrendCategories.MaxAverageMonths} months");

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
