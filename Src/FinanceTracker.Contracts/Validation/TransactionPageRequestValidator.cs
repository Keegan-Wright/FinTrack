using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a page that can exist, of a size the server will send.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<TransactionPageRequest>>]
public class TransactionPageRequestValidator : AbstractValidator<TransactionPageRequest>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public TransactionPageRequestValidator()
    {
        RuleFor(x => x.Filter).NotNull().WithMessage("Choose which transactions");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(0).WithMessage("Choose a page from 0");

        RuleFor(x => x.PageSize).InclusiveBetween(1, TransactionPageRequest.MaxPageSize)
            .WithMessage($"Choose a page size from 1 to {TransactionPageRequest.MaxPageSize}");

        RuleFor(x => x.Sorts).NotNull().WithMessage("Choose how to sort them");
        RuleForEach(x => x.Sorts).Must(static x => Enum.IsDefined(x.Column)).WithMessage("Choose a column to sort by");
    }
}
