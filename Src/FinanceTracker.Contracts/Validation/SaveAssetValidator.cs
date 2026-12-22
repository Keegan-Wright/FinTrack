using FinanceTracker.Contracts.Assets;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a name, a kind of asset, and a reminder, when there is one, from 1 to
/// <see cref="MaxRemindEveryMonths"/> months. Only cash or investments can be an ISA.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SaveAsset>>]
public class SaveAssetValidator : AbstractValidator<SaveAsset>
{
    /// <summary>
    /// The months between reminders offered when the user turns one on.
    /// </summary>
    public const int DefaultRemindEveryMonths = 3;

    /// <summary>
    /// The most months between reminders, matching the domain's.
    /// </summary>
    public const int MaxRemindEveryMonths = 24;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public SaveAssetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");

        RuleFor(x => x.Kind).IsInEnum().WithMessage("Choose what it is");

        RuleFor(x => x.RemindEveryMonths)
            .InclusiveBetween(1, MaxRemindEveryMonths)
            .When(x => x.RemindEveryMonths is not null)
            .WithMessage($"Remind you every 1 to {MaxRemindEveryMonths} months");

        RuleFor(x => x.AddedEachMonth).GreaterThanOrEqualTo(0)
            .When(static x => x.AddedEachMonth is not null)
            .WithMessage("What's added each month can't be less than 0");

        RuleFor(x => x.IsIsa).Equal(false)
            .When(static x => x.Kind is not (AssetKind.Investments or AssetKind.Cash))
            .WithMessage("Only cash or investments can be an ISA");
    }
}
