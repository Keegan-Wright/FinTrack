using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Up to <see cref="MaxContacts"/> people, each with a name, and the text kept short enough to print.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveEmergencyPack>>]
public class SaveEmergencyPackValidator : AbstractValidator<SaveEmergencyPack>
{
    /// <summary>
    /// The most people it can list, matching the domain's.
    /// </summary>
    public const int MaxContacts = 20;

    /// <summary>
    /// The longest the free text section can be.
    /// </summary>
    public const int MaxNotesLength = 4000;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveEmergencyPackValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(MaxNotesLength)
            .WithMessage($"Keep it to {MaxNotesLength} characters");

        RuleFor(x => x.Contacts).Must(static x => x.Count <= MaxContacts)
            .WithMessage($"List at most {MaxContacts} people");

        RuleForEach(x => x.Contacts).SetValidator(new PackContactValidator());
    }
}
