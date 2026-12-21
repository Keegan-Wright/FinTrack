using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a target age from 18 to 100, inflation from -5% to 20%, growth rates from -50% to 50% with each kind
/// once, and a monthly saving within a million either way.
/// </summary>
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<ProjectionSettings>>]
public class ProjectionSettingsValidator : AbstractValidator<ProjectionSettings>
{
    /// <summary>
    /// The youngest target age, matching the domain's.
    /// </summary>
    public const int YoungestTargetAge = 18;

    /// <summary>
    /// The oldest target age, matching the domain's.
    /// </summary>
    public const int OldestTargetAge = 100;

    /// <summary>
    /// The lowest inflation, matching the domain's.
    /// </summary>
    public const decimal LowestInflation = -5;

    /// <summary>
    /// The highest inflation, matching the domain's.
    /// </summary>
    public const decimal HighestInflation = 20;

    /// <summary>
    /// The lowest growth rate, matching the domain's.
    /// </summary>
    public const decimal LowestRate = -50;

    /// <summary>
    /// The highest growth rate, matching the domain's.
    /// </summary>
    public const decimal HighestRate = 50;

    /// <summary>
    /// The most saved or spent a month.
    /// </summary>
    public const decimal MostMonthlySaving = 1_000_000;

    /// <summary>
    /// Sets up the rules.
    /// </summary>
    public ProjectionSettingsValidator()
    {
        RuleFor(x => x.BornIn)
            .Must(static x => x!.Value.Year >= 1900)
            .When(static x => x.BornIn is not null)
            .WithMessage("Choose the month you were born");

        RuleFor(x => x.TargetAge).InclusiveBetween(YoungestTargetAge, OldestTargetAge)
            .WithMessage($"Choose an age from {YoungestTargetAge} to {OldestTargetAge}");

        RuleFor(x => x.Inflation).InclusiveBetween(LowestInflation, HighestInflation)
            .WithMessage($"Inflation goes from {LowestInflation}% to {HighestInflation}%");

        RuleForEach(x => x.GrowthRates).ChildRules(static rate =>
        {
            rate.RuleFor(x => x.Kind).IsInEnum().WithMessage("Choose a kind of asset");
            rate.RuleFor(x => x.Rate).InclusiveBetween(LowestRate, HighestRate)
                .When(static x => x.Rate is not null)
                .WithMessage($"Growth goes from {LowestRate}% to {HighestRate}%");
        });

        RuleFor(x => x.GrowthRates)
            .Must(static x => x.Select(static rate => rate.Kind).Distinct().Count() == x.Count)
            .WithMessage("Give each kind of asset one rate");

        RuleFor(x => x.MonthlySaving).InclusiveBetween(-MostMonthlySaving, MostMonthlySaving)
            .When(static x => x.MonthlySaving is not null)
            .WithMessage("Choose a monthly saving within a million either way");
    }
}
