using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires cards the dashboard has, each once, with only cards in the order hidden.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<DashboardCards>>]
public class DashboardCardsValidator : AbstractValidator<DashboardCards>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public DashboardCardsValidator()
    {
        RuleFor(x => x.Order).NotNull();
        RuleFor(x => x.Hidden).NotNull();
        RuleForEach(x => x.Order).IsInEnum().WithMessage("Choose a card the dashboard has");
        RuleForEach(x => x.Hidden).IsInEnum().WithMessage("Choose a card the dashboard has");

        RuleFor(x => x.Order)
            .Must(static x => x.Distinct().Count() == x.Count).WithMessage("Put each card in once")
            .When(static x => x.Order is not null);

        RuleFor(x => x.Hidden)
            .Must(static (layout, hidden) => hidden.All(layout.Order.Contains))
            .WithMessage("Only hide cards on the dashboard")
            .When(static x => x.Order is not null && x.Hidden is not null);
    }
}
