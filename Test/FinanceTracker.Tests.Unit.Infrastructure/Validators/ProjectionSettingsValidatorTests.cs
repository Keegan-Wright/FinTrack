using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ProjectionSettingsValidatorTests : UnitTestBase
{
    private readonly ProjectionSettingsValidator _subject = new();

    [Test]
    public async Task ValidateAsync_WithAGoalAndAWithdrawal_IsValid()
    {
        // Arrange
        ProjectionSettings settings = new()
        {
            GrowthRates = [new ProjectionGrowthRate { Kind = AssetKind.Pension, Swing = 0 }],
            Goal = new ProjectionGoal { Amount = 1m, Age = 60 },
            Withdrawals = [Withdrawal("Deposit", 1m, 40)]
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments(-1)]
    [Arguments(51)]
    public async Task ValidateAsync_SwingOutOfRange_IsInvalid(int swing)
    {
        // Arrange
        ProjectionSettings settings = new()
        {
            GrowthRates = [new ProjectionGrowthRate { Kind = AssetKind.Pension, Swing = swing }]
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(0, 60)]
    [Arguments(100, 17)]
    [Arguments(100, 101)]
    public async Task ValidateAsync_GoalOutOfRange_IsInvalid(int amount, int age)
    {
        // Arrange
        ProjectionSettings settings = new() { Goal = new ProjectionGoal { Amount = amount, Age = age } };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.Errors).HasSingleItem();
    }

    [Test]
    [Arguments("", 100, 40)]
    [Arguments("Deposit", 0, 40)]
    [Arguments("Deposit", 100, 101)]
    public async Task ValidateAsync_WithdrawalIncomplete_IsInvalid(string name, int amount, int age)
    {
        // Arrange
        ProjectionSettings settings = new() { Withdrawals = [Withdrawal(name, amount, age)] };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.Errors).HasSingleItem();
    }

    [Test]
    public async Task ValidateAsync_TooManyWithdrawals_IsInvalid()
    {
        // Arrange
        ProjectionSettings settings = new()
        {
            Withdrawals = Enumerable.Range(0, 11).Select(static _ => Withdrawal("Deposit", 1m, 40)).ToList()
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(ProjectionSettings.Withdrawals)]);
    }

    private static ProjectionWithdrawal Withdrawal(string name, decimal amount, int age) =>
        new() { Name = name, Amount = amount, Age = age };
}
