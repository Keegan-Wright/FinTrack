using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires an income of 0 or more.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<UpdateOwnIncome>>]
public class UpdateOwnIncomeValidator : AbstractValidator<UpdateOwnIncome>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public UpdateOwnIncomeValidator()
    {
        RuleFor(x => x.MonthlyIncome)
            .GreaterThanOrEqualTo(0).WithMessage("Monthly income must be 0 or more");
    }
}
