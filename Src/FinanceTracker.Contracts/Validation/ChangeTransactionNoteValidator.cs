using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Keeps the note to <see cref="ChangeTransactionNote.MaxNoteLength"/> characters. A blank one clears it.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ChangeTransactionNote>>]
public class ChangeTransactionNoteValidator : AbstractValidator<ChangeTransactionNote>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ChangeTransactionNoteValidator()
    {
        RuleFor(x => x.Note)
            .MaximumLength(ChangeTransactionNote.MaxNoteLength)
            .WithMessage($"Keep the note to {ChangeTransactionNote.MaxNoteLength} characters");
    }
}
