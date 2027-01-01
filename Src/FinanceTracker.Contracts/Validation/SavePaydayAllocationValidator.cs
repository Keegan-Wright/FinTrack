using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires an account, a fixed amount over 0 or another account to move money in from when that's the basis, at
/// least one person paying in when it's the household's pay, at most 50 lines with one taking what's left,
/// and each line to hold what its kind, destination and amount need.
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

        RuleFor(x => x.Sharing)
            .NotNull().WithMessage("Choose how you share your costs")
            .IsInEnum().WithMessage("Choose how you share your costs")
            .When(static x => x.Basis == AllocationBasis.HouseholdPay);

        RuleFor(x => x.RestAccountId)
            .NotEqual(x => x.AccountId).WithMessage("Choose another account to move the rest on to")
            .When(static x => x.Basis == AllocationBasis.HouseholdPay && x.RestAccountId is not null);

        RuleFor(x => x.Payers)
            .NotEmpty().WithMessage("Choose who pays in")
            .Must(static x => x.DistinctBy(static payer => payer.MemberId).Count() == x.Count)
            .WithMessage("Each person can only be there once")
            .Must(static x => x.TrueForAll(static payer => payer.Kept >= 0))
            .WithMessage("An amount kept must be 0 or more")
            .When(static x => x.Basis == AllocationBasis.HouseholdPay);

        RuleFor(x => x.IsShownToPayers)
            .Equal(false).WithMessage("Only the household's allocation can be shown to others")
            .When(static x => x.Basis != AllocationBasis.HouseholdPay);

        RuleFor(x => x.Lines)
            .Must(static x => x.Count <= MaximumLines)
            .WithMessage($"An allocation can have at most {MaximumLines} lines");

        RuleFor(x => x.Lines)
            .Must(static x => x.Count(static line => line.Kind == AllocationLineKind.Remainder) <= 1)
            .WithMessage("Only one line can take what's left");

        RuleForEach(x => x.Lines).SetValidator(new PaydayAllocationLineValidator());
    }
}
