using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires the transactions, chosen or by filter, and what the change needs, e.g. tags to add.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeTransactions>>]
public class ChangeTransactionsValidator : AbstractValidator<ChangeTransactions>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeTransactionsValidator()
    {
        RuleFor(x => x.Change).IsInEnum();

        RuleFor(x => x.TransactionIds)
            .NotEmpty()
            .WithMessage("Choose the transactions to change")
            .When(static x => x.Filter is null);

        RuleFor(x => x.TransactionIds)
            .Empty()
            .WithMessage("Choose transactions or a filter, not both")
            .When(static x => x.Filter is not null);

        RuleFor(x => x.TransactionIds)
            .Must(static x => x.Count <= ChangeTransactions.MaxTransactions)
            .WithMessage($"Change at most {ChangeTransactions.MaxTransactions:n0} transactions at once");

        RuleFor(x => x.TagIds)
            .NotEmpty().When(static x => x.Change is BulkChange.AddTags or BulkChange.RemoveTags)
            .WithMessage("Choose a tag");

        RuleFor(x => x.From)
            .MaximumLength(ExpectMoneyBack.MaxFromLength);
    }
}
