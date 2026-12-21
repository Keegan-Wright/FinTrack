using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name, with each detail kept short and an email address that looks like one.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<PackContact>>]
public class PackContactValidator : AbstractValidator<PackContact>
{
    /// <summary>
    /// The longest a name, role or email address can be.
    /// </summary>
    public const int MaxLength = 200;

    /// <summary>
    /// The longest a phone number can be.
    /// </summary>
    public const int MaxPhoneLength = 40;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public PackContactValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
        RuleFor(x => x.Name).MaximumLength(MaxLength).WithMessage($"Keep the name to {MaxLength} characters");
        RuleFor(x => x.Role).MaximumLength(MaxLength).WithMessage($"Keep who they are to {MaxLength} characters");

        RuleFor(x => x.Phone).MaximumLength(MaxPhoneLength)
            .WithMessage($"Keep the phone number to {MaxPhoneLength} characters");

        RuleFor(x => x.Email).MaximumLength(MaxLength)
            .WithMessage($"Keep the email address to {MaxLength} characters");

        RuleFor(x => x.Email).EmailAddress().When(static x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("That doesn't look like an email address");
    }
}
