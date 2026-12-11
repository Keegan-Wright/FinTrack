using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// A known frequency, a number kept within <see cref="BackupKeepRules"/>, and when a new password is given, one of
/// <see cref="BackupPasswordRules"/> length typed the same twice.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveBackupSettings>>]
public class SaveBackupSettingsValidator : AbstractValidator<SaveBackupSettings>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveBackupSettingsValidator()
    {
        RuleFor(x => x.Frequency).IsInEnum().WithMessage("Choose how often");
        RuleFor(x => x.Day).IsInEnum().WithMessage("Choose a day");
        RuleFor(x => x.Keep)
            .InclusiveBetween(BackupKeepRules.Minimum, BackupKeepRules.Maximum)
            .WithMessage($"Keep between {BackupKeepRules.Minimum} and {BackupKeepRules.Maximum}");

        When(static x => x.Password is not null, () =>
        {
            RuleFor(x => x.Password).Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Enter a password")
                .MinimumLength(BackupPasswordRules.MinimumLength).WithMessage(BackupPasswordRules.TooShort)
                .MaximumLength(BackupPasswordRules.MaximumLength).WithMessage(BackupPasswordRules.TooLong);
            RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("The passwords don't match");
        });
    }
}
