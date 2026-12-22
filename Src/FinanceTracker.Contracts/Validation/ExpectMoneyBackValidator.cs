using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires the payment, an amount more than 0, a day to be back by, and who from no longer than
/// <see cref="ExpectMoneyBack.MaxFromLength"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ExpectMoneyBack>>]
public class ExpectMoneyBackValidator : AbstractValidator<ExpectMoneyBack>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ExpectMoneyBackValidator()
    {
        RuleFor(x => x.TransactionId).NotEmpty().WithMessage("Choose a payment");

        RuleFor(x => x.Amount).NotNull().WithMessage("Enter how much you expect back")
            .GreaterThan(0).WithMessage("Enter more than nothing");

        RuleFor(x => x.DueOn).NotNull().WithMessage("Choose when it should be back by");

        RuleFor(x => x.From).MaximumLength(ExpectMoneyBack.MaxFromLength)
            .WithMessage($"Use {ExpectMoneyBack.MaxFromLength} characters or fewer");
    }
}
