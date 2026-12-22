using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a what if change to hold what its kind needs. That's a bill, goal or debt to point at, an amount, a day,
/// how often a new bill is paid, and a loan's repayment and months.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ScenarioChange>>]
public class ScenarioChangeValidator : AbstractValidator<ScenarioChange>
{
    /// <summary>
    /// The longest a one-off spend's name can be.
    /// </summary>
    public const int MaximumNameLength = 100;

    /// <summary>
    /// The most months a loan can be repaid over, 50 years.
    /// </summary>
    public const int MaximumMonths = 600;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ScenarioChangeValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Choose what to try");

        RuleFor(x => x.TargetId).NotEmpty().WithMessage("Choose a bill")
            .When(static x => x.Kind == ScenarioChangeKind.CancelBill);

        RuleFor(x => x.TargetId).NotEmpty().WithMessage("Choose a savings goal")
            .When(static x => x.Kind == ScenarioChangeKind.MoreToGoal);

        RuleFor(x => x.TargetId).NotEmpty().WithMessage("Choose a debt")
            .When(static x => x.Kind == ScenarioChangeKind.MoreToDebt);

        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("An amount must be more than 0")
            .When(static x => x.Kind is ScenarioChangeKind.MoreToGoal or ScenarioChangeKind.MoreToDebt
                or ScenarioChangeKind.OneOffSpend or ScenarioChangeKind.NewBill or ScenarioChangeKind.TakeLoan);

        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).WithMessage("Pay must be 0 or more")
            .When(static x => x.Kind == ScenarioChangeKind.ChangePay);

        RuleFor(x => x.On).NotNull().WithMessage("Choose a day")
            .When(static x => x.Kind is ScenarioChangeKind.ChangePay or ScenarioChangeKind.OneOffSpend
                or ScenarioChangeKind.NewBill or ScenarioChangeKind.TakeLoan);

        RuleFor(x => x.Frequency).NotNull().WithMessage("Choose how often it's paid").IsInEnum()
            .WithMessage("Choose how often it's paid")
            .When(static x => x.Kind == ScenarioChangeKind.NewBill);

        RuleFor(x => x.Repayment).NotNull().WithMessage("A repayment must be more than 0")
            .GreaterThan(0).WithMessage("A repayment must be more than 0")
            .When(static x => x.Kind == ScenarioChangeKind.TakeLoan);

        RuleFor(x => x.Deposit).GreaterThanOrEqualTo(0).WithMessage("A deposit must be 0 or more")
            .When(static x => x.Kind == ScenarioChangeKind.TakeLoan && x.Deposit is not null);

        RuleFor(x => x.Months).NotNull().WithMessage("Repay it over 1 month or more")
            .InclusiveBetween(1, MaximumMonths).WithMessage($"Repay it over 1 to {MaximumMonths} months")
            .When(static x => x.Kind == ScenarioChangeKind.TakeLoan);

        RuleFor(x => x.Name).MaximumLength(MaximumNameLength)
            .WithMessage($"A name can be at most {MaximumNameLength} characters");
    }
}
