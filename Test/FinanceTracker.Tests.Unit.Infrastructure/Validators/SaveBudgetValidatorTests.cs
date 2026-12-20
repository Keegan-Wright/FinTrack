using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveBudgetValidatorTests : UnitTestBase
{
    private readonly SaveBudgetValidator _subject = new();

    [Test]
    public async Task ValidateAsync_NameTagAndLimit_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Groceries",
            TagIds = [Guid.CreateVersion7()],
            MonthlyLimit = 0m
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NothingFilledIn_IsInvalid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget { MonthlyLimit = -1m },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName)).IsEquivalentTo(
            [nameof(SaveBudget.Name), nameof(SaveBudget.TagIds), nameof(SaveBudget.MonthlyLimit)]);
    }

    [Test]
    public async Task ValidateAsync_UnknownRolloverMode_IsInvalid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Groceries",
            TagIds = [Guid.CreateVersion7()],
            RolloverMode = (RolloverMode)9
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(SaveBudget.RolloverMode)]);
    }

    [Test]
    public async Task ValidateAsync_AnAccountWithoutTags_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Joint account",
            AccountIds = [Guid.CreateVersion7()],
            MonthlyLimit = 1500m
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NoTagsOrAccounts_SaysToChooseOne()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Groceries",
            MonthlyLimit = 400m
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose at least one tag or account"]);
    }

    [Test]
    public async Task ValidateAsync_AnAccountTwice_IsInvalid()
    {
        // Arrange
        Guid account = Guid.CreateVersion7();

        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Joint account",
            AccountIds = [account, account],
            MonthlyLimit = 1500m
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Each account can only be chosen once"]);
    }

    [Test]
    public async Task ValidateAsync_AOneOff_NeedsNoMonthlyLimitOrRollover()
    {
        // Arrange
        SaveBudget trip = Trip();
        trip.MonthlyLimit = -1m;
        trip.RolloverMode = (RolloverMode)9;

        // Act
        ValidationResult result = await _subject.ValidateAsync(trip, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_AOneOffWithNothingFilledIn_AsksForItsDays()
    {
        // Arrange
        SaveBudget trip = Trip();
        trip.OneOff = new OneOffBudget { Total = -1m };

        // Act
        ValidationResult result = await _subject.ValidateAsync(trip, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo(["OneOff.StartsOn", "OneOff.EndsOn", "OneOff.Total"]);
    }

    [Test]
    public async Task ValidateAsync_AOneOffEndingBeforeItStarts_IsInvalid()
    {
        // Arrange
        SaveBudget trip = Trip();
        trip.OneOff!.EndsOn = trip.OneOff.StartsOn.AddDays(-1);

        // Act
        ValidationResult result = await _subject.ValidateAsync(trip, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose its last day, on or after the first"]);
    }

    [Test]
    public async Task ValidateAsync_AOneOffCountingFromAfterItStarts_IsInvalid()
    {
        // Arrange
        SaveBudget trip = Trip();
        trip.OneOff!.CountsFrom = trip.OneOff.StartsOn.AddDays(1);

        // Act
        ValidationResult result = await _subject.ValidateAsync(trip, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["It can only count from its first day or earlier"]);
    }

    [Test]
    public async Task ValidateAsync_AOneOffWithAGoalAndANewOne_IsInvalid()
    {
        // Arrange
        SaveBudget trip = Trip();
        trip.SavingsGoalId = Guid.CreateVersion7();
        trip.CreateSavingsGoal = true;

        // Act
        ValidationResult result = await _subject.ValidateAsync(trip, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose a goal or make a new one, not both"]);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ValidateAsync_AMonthlyBudgetSavedUpFor_IsInvalid(bool newGoal)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBudget
        {
            Name = "Groceries",
            TagIds = [Guid.CreateVersion7()],
            SavingsGoalId = newGoal ? null : Guid.CreateVersion7(),
            CreateSavingsGoal = newGoal
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Only a one-off budget can be saved up for"]);
    }

    private static SaveBudget Trip() => new()
    {
        Name = "Spain",
        TagIds = [Guid.CreateVersion7()],
        OneOff = new OneOffBudget
        {
            StartsOn = new DateOnly(2026, 6, 1), EndsOn = new DateOnly(2026, 6, 14), Total = 1500m
        }
    };
}
