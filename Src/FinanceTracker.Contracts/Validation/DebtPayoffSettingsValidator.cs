using FinanceTracker.Contracts.Debts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a strategy and an extra from 0 to a million a month.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<DebtPayoffSettings>>]
public class DebtPayoffSettingsValidator : AbstractValidator<DebtPayoffSettings>
{
    /// <summary>
    /// The most extra a month, matching the domain's.
    /// </summary>
    public const decimal MostExtra = 1_000_000;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public DebtPayoffSettingsValidator()
    {
        RuleFor(x => x.Strategy).IsInEnum().WithMessage("Choose which debt to pay first");

        RuleFor(x => x.Extra).InclusiveBetween(0, MostExtra)
            .WithMessage("Choose an extra from 0 to a million a month");
    }
}
