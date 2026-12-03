using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a payday allocation line to hold what its kind, destination and amount need, see
/// <see cref="SavePaydayAllocationValidator"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<PaydayAllocationLine>>]
public class PaydayAllocationLineValidator : AbstractValidator<PaydayAllocationLine>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public PaydayAllocationLineValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Choose what the line is for");
        RuleFor(x => x.Destination).IsInEnum().WithMessage("Choose where the money goes");
        RuleFor(x => x.Amount).IsInEnum().WithMessage("Choose how much");

        RuleFor(x => x.TargetId).NotNull().WithMessage("Choose what the line is for")
            .When(static x => PointsAtSomething(x.Kind));

        RuleFor(x => x.Name).NotEmpty().WithMessage("Name where the money goes")
            .When(static x => x.Kind == AllocationLineKind.Elsewhere);

        RuleFor(x => x.DestinationAccountId).NotNull().WithMessage("Choose the account the money goes to")
            .When(static x => x.Destination == AllocationDestination.Account);

        RuleFor(x => x.Amount).Equal(AllocationAmount.Suggested)
            .WithMessage("The line taking what's left can't have an amount of its own")
            .When(static x => x.Kind == AllocationLineKind.Remainder);

        RuleFor(x => x.Amount).NotEqual(AllocationAmount.Suggested)
            .WithMessage("Give an amount or a percentage for money going elsewhere")
            .When(static x => x.Kind == AllocationLineKind.Elsewhere);

        RuleFor(x => x.Value).NotNull().GreaterThanOrEqualTo(0).WithMessage("An amount must be 0 or more")
            .When(static x => x.Amount == AllocationAmount.Fixed);

        RuleFor(x => x.Value).NotNull().GreaterThan(0).LessThanOrEqualTo(100)
            .WithMessage("A percentage must be more than 0 and no more than 100")
            .When(static x => x.Amount == AllocationAmount.Percent);
    }

    /// <summary>
    /// Whether a line of <paramref name="kind"/> is for a budget, goal or debt.
    /// </summary>
    /// <param name="kind">The line's kind.</param>
    private static bool PointsAtSomething(AllocationLineKind kind) =>
        kind is AllocationLineKind.Budget or AllocationLineKind.SavingsGoal or AllocationLineKind.Debt;
}
