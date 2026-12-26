using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FluentValidation;

namespace FinanceTracker.Contracts.Validation;

/// <summary>
/// Requires a target age from 18 to 100, inflation from -5% to 20%, growth rates from -50% to 50% and swings from 0 to
/// 50 with each kind once, and a monthly saving within a million either way. A goal and up to 10 withdrawals each need
/// an amount and an age from 18 to 100, and a withdrawal a name.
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
    /// The largest swing, matching the domain's.
    /// </summary>
    public const decimal HighestSwing = 50;

    /// <summary>
    /// The most withdrawals, matching the domain's.
    /// </summary>
    public const int MostWithdrawals = 10;

    /// <summary>
    /// The largest goal or withdrawal.
    /// </summary>
    public const decimal LargestAmount = 1_000_000_000;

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

            rate.RuleFor(x => x.Swing).InclusiveBetween(0, HighestSwing)
                .When(static x => x.Swing is not null)
                .WithMessage($"Ups and downs go from 0% to {HighestSwing}%");
        });

        RuleFor(x => x.GrowthRates)
            .Must(static x => x.Select(static rate => rate.Kind).Distinct().Count() == x.Count)
            .WithMessage("Give each kind of asset one rate");

        RuleFor(x => x.MonthlySaving).InclusiveBetween(-MostMonthlySaving, MostMonthlySaving)
            .When(static x => x.MonthlySaving is not null)
            .WithMessage("Choose a monthly saving within a million either way");

        RuleFor(x => x.Goal!).ChildRules(static goal =>
        {
            goal.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Say how much you'd like to have")
                .LessThanOrEqualTo(LargestAmount).WithMessage("Choose a goal of up to a billion");

            goal.RuleFor(x => x.Age).InclusiveBetween(YoungestTargetAge, OldestTargetAge)
                .WithMessage($"Choose a goal's age from {YoungestTargetAge} to {OldestTargetAge}");
        }).When(static x => x.Goal is not null);

        RuleFor(x => x.Withdrawals).Must(static x => x.Count <= MostWithdrawals)
            .WithMessage($"Plan up to {MostWithdrawals} withdrawals");

        RuleForEach(x => x.Withdrawals).ChildRules(static withdrawal =>
        {
            withdrawal.RuleFor(x => x.Name).NotEmpty().WithMessage("Name each withdrawal")
                .MaximumLength(ProjectionWithdrawal.MaxNameLength)
                .WithMessage($"Keep names to {ProjectionWithdrawal.MaxNameLength} characters");

            withdrawal.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Say how much each withdrawal is")
                .LessThanOrEqualTo(LargestAmount).WithMessage("Choose withdrawals of up to a billion");

            withdrawal.RuleFor(x => x.Age).InclusiveBetween(YoungestTargetAge, OldestTargetAge)
                .WithMessage($"Choose each withdrawal's age from {YoungestTargetAge} to {OldestTargetAge}");

            withdrawal.RuleFor(x => x.TakenFrom).IsInEnum().WithMessage("Choose where each withdrawal comes from");
        });
    }
}
