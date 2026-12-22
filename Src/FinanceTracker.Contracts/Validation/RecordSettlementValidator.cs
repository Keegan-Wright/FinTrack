using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires an amount more than 0, a direction, and a note no longer than
/// <see cref="RecordSettlement.MaxNoteLength"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<RecordSettlement>>]
public class RecordSettlementValidator : AbstractValidator<RecordSettlement>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public RecordSettlementValidator()
    {
        RuleFor(x => x.Amount).NotNull().WithMessage("Enter how much was paid")
            .GreaterThan(0).WithMessage("Enter more than nothing");

        RuleFor(x => x.Direction).IsInEnum().WithMessage("Choose who paid");

        RuleFor(x => x.Note).MaximumLength(RecordSettlement.MaxNoteLength)
            .WithMessage($"Use {RecordSettlement.MaxNoteLength} characters or fewer");
    }
}
