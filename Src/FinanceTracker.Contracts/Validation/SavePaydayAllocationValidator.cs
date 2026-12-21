using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires an account, a fixed amount over 0 or another account to move money in from when that's the basis, at
/// most 50 lines with one taking what's left, and each line to hold what its kind, destination and amount need.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SavePaydayAllocation>>]
public class SavePaydayAllocationValidator : AbstractValidator<SavePaydayAllocation>
{
    /// <summary>
    /// The most lines an allocation can have.
    /// </summary>
    public const int MaximumLines = 50;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SavePaydayAllocationValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty().WithMessage("Choose the account the money arrives in");

        RuleFor(x => x.Basis).IsInEnum().WithMessage("Choose what's shared out");

        RuleFor(x => x.FixedAmount)
            .GreaterThan(0).WithMessage("A fixed amount must be more than 0")
            .NotNull().WithMessage("A fixed amount must be more than 0")
            .When(static x => x.Basis == AllocationBasis.FixedAmount);

        RuleFor(x => x.FromAccountId)
            .NotNull().WithMessage("Choose another account the money is moved in from")
            .NotEqual(x => x.AccountId).WithMessage("Choose another account the money is moved in from")
            .When(static x => x.Basis == AllocationBasis.MovedIn);

        RuleFor(x => x.Lines)
            .Must(static x => x.Count <= MaximumLines)
            .WithMessage($"An allocation can have at most {MaximumLines} lines");

        RuleFor(x => x.Lines)
            .Must(static x => x.Count(static line => line.Kind == AllocationLineKind.Remainder) <= 1)
            .WithMessage("Only one line can take what's left");

        RuleForEach(x => x.Lines).SetValidator(new PaydayAllocationLineValidator());
    }
}
