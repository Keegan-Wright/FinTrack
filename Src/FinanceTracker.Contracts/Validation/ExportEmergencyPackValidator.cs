using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// A password, when there is one, follows the backup's rules and is typed the same twice.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ExportEmergencyPack>>]
public class ExportEmergencyPackValidator : AbstractValidator<ExportEmergencyPack>
{
    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ExportEmergencyPackValidator()
    {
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
