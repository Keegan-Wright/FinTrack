using FinanceTracker.Contracts.Rules;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name, at least one valid condition, see <see cref="RuleConditionValidator"/>, and at least one action
/// a tag for each add tag action, a bank classification for each hide action, a bill for each pay bill action, at most
/// one action that decides the transfer answer and at most one that pays a bill. Split parts are at least two, each its
/// own tag or person, adding up to 100%, and there's at most one note.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveRule>>]
public class SaveRuleValidator : AbstractValidator<SaveRule>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveRuleValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");

        RuleFor(x => x.MatchMode).IsInEnum().WithMessage("Choose all or any");

        RuleFor(x => x.Conditions).NotEmpty().WithMessage("Add at least one condition");
        RuleForEach(x => x.Conditions).SetValidator(new RuleConditionValidator());

        RuleFor(x => x.Actions).NotEmpty().WithMessage("Add at least one action");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => DecidesTransfer(action.Type)) <= 1)
            .WithMessage("Only one action can decide whether it's a transfer");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => action.Type == RuleActionType.PayBill) <= 1)
            .WithMessage("A rule can only pay one bill");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => action.Type == RuleActionType.PayDebt) <= 1)
            .WithMessage("A rule can only pay off one debt");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => IsForAsset(action.Type)) <= 1)
            .WithMessage("A rule can only link one asset");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => action.Type == RuleActionType.AddNote) <= 1)
            .WithMessage("A rule can only give one note");

        RuleFor(x => x.Actions)
            .Must(x => x.Count(static action => action.Type == RuleActionType.BelongTo) <= 1)
            .WithMessage("A rule can only say one person it belongs to");

        RuleFor(x => x.Actions)
            .Must(static x => SplitParts(x).Count != 1)
            .WithMessage("Split it into at least two parts");

        RuleFor(x => x.Actions)
            .Must(static x => SplitParts(x) is not { Count: > 1 } parts ||
                              parts.Sum(static part => part.Percent ?? 0) == 100)
            .WithMessage("The parts must add up to 100%");

        RuleFor(x => x.Actions)
            .Must(static x => SplitParts(x).Select(static part => (part.ClassificationId, part.HouseholdMemberId))
                .Distinct().Count() == SplitParts(x).Count)
            .WithMessage("Give each part its own tag or person");

        RuleForEach(x => x.Actions).ChildRules(action =>
        {
            action.RuleFor(x => x.Type).IsInEnum().WithMessage("Choose what the action does");

            action.RuleFor(x => x.ClassificationId)
                .NotNull()
                .When(x => x.Type == RuleActionType.AddTag)
                .WithMessage("Choose a tag");

            action.RuleFor(x => x.ClassificationId)
                .Null()
                .When(x => x.Type is not (RuleActionType.AddTag or RuleActionType.SplitPart))
                .WithMessage("Only add tag and split take a tag");

            action.RuleFor(x => x.Percent)
                .NotNull()
                .WithMessage("Enter the part's percentage")
                .ExclusiveBetween(0, 100)
                .WithMessage("Over 0% and under 100%")
                .When(x => x.Type == RuleActionType.SplitPart);

            action.RuleFor(x => x.Percent)
                .Null()
                .When(x => x.Type != RuleActionType.SplitPart)
                .WithMessage("Only split takes a percentage");

            action.RuleFor(x => x.HouseholdMemberId)
                .NotNull()
                .When(x => x.Type == RuleActionType.BelongTo)
                .WithMessage("Choose who it belongs to");

            action.RuleFor(x => x.HouseholdMemberId)
                .Null()
                .When(x => x.Type is not (RuleActionType.SplitPart or RuleActionType.BelongTo))
                .WithMessage("Only split and belongs to take a person");

            action.RuleFor(x => x.Note)
                .NotEmpty()
                .WithMessage("Write the note")
                .MaximumLength(RuleAction.MaxNoteLength)
                .WithMessage($"Keep the note to {RuleAction.MaxNoteLength} characters")
                .When(x => x.Type == RuleActionType.AddNote);

            action.RuleFor(x => x.Note)
                .Empty()
                .When(x => x.Type != RuleActionType.AddNote)
                .WithMessage("Only add note takes a note");

            action.RuleFor(x => x.BankClassification)
                .NotEmpty()
                .When(x => x.Type == RuleActionType.HideClassification)
                .WithMessage("Enter the bank classification to hide");

            action.RuleFor(x => x.BankClassification)
                .Empty()
                .When(x => x.Type != RuleActionType.HideClassification)
                .WithMessage("Only hiding takes a bank classification");

            action.RuleFor(x => x.BillId)
                .NotNull()
                .When(x => x.Type == RuleActionType.PayBill)
                .WithMessage("Choose a bill");

            action.RuleFor(x => x.BillId)
                .Null()
                .When(x => x.Type != RuleActionType.PayBill)
                .WithMessage("Only pay bill takes a bill");

            action.RuleFor(x => x.DebtId)
                .NotNull()
                .When(x => x.Type == RuleActionType.PayDebt)
                .WithMessage("Choose a debt");

            action.RuleFor(x => x.DebtId)
                .Null()
                .When(x => x.Type != RuleActionType.PayDebt)
                .WithMessage("Only pay debt takes a debt");

            action.RuleFor(x => x.AssetId)
                .NotNull()
                .When(x => IsForAsset(x.Type))
                .WithMessage("Choose an asset");

            action.RuleFor(x => x.AssetId)
                .Null()
                .When(x => !IsForAsset(x.Type))
                .WithMessage("Only an asset's actions take an asset");
        });
    }

    /// <summary>
    /// The actions that split it.
    /// </summary>
    /// <param name="actions">The rule's actions.</param>
    private static List<RuleAction> SplitParts(IEnumerable<RuleAction> actions) =>
        actions.Where(static x => x.Type == RuleActionType.SplitPart).ToList();

    private static bool DecidesTransfer(RuleActionType type) =>
        type is RuleActionType.MarkAsTransfer or RuleActionType.MarkNotATransfer;

    /// <summary>
    /// Whether the action says which asset a transaction is for, paid into or a cost of.
    /// </summary>
    /// <param name="type">The action's type.</param>
    private static bool IsForAsset(RuleActionType type) =>
        type is RuleActionType.PayIntoAsset or RuleActionType.AssetCost;
}
