using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name, a kind and a date. It runs for 1 to <see cref="MaxRenewEveryMonths"/> months, reminds 0 to
/// <see cref="MaxRemindDaysBefore"/> days before, and its text is kept short.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveRenewal>>]
public class SaveRenewalValidator : AbstractValidator<SaveRenewal>
{
    /// <summary>
    /// The most months it can run for, matching the domain's.
    /// </summary>
    public const int MaxRenewEveryMonths = 120;

    /// <summary>
    /// The most days before it's due a reminder can be, matching the domain's.
    /// </summary>
    public const int MaxRemindDaysBefore = 365;

    /// <summary>
    /// The longest a name, provider or reference can be.
    /// </summary>
    public const int MaxShortLength = 200;

    /// <summary>
    /// The longest its notes can be.
    /// </summary>
    public const int MaxNotesLength = 2000;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveRenewalValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");

        RuleFor(x => x.Name).MaximumLength(MaxShortLength)
            .WithMessage($"Keep the name to {MaxShortLength} characters");

        RuleFor(x => x.Kind).IsInEnum().WithMessage("Choose what it is");

        RuleFor(x => x.RenewsOn).NotEqual(default(DateOnly)).WithMessage("Choose when it's due");

        RuleFor(x => x.RenewEveryMonths).InclusiveBetween(1, MaxRenewEveryMonths)
            .WithMessage($"It runs for 1 to {MaxRenewEveryMonths} months");

        RuleFor(x => x.RemindDaysBefore).InclusiveBetween(0, MaxRemindDaysBefore)
            .WithMessage($"Remind you 0 to {MaxRemindDaysBefore} days before");

        RuleFor(x => x.Provider).MaximumLength(MaxShortLength)
            .WithMessage($"Keep who it's with to {MaxShortLength} characters");

        RuleFor(x => x.Reference).MaximumLength(MaxShortLength)
            .WithMessage($"Keep the reference to {MaxShortLength} characters");

        RuleFor(x => x.Notes).MaximumLength(MaxNotesLength)
            .WithMessage($"Keep the notes to {MaxNotesLength} characters");
    }
}
