using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class DebtPayoffSettingsValidatorTests : UnitTestBase
{
    private readonly DebtPayoffSettingsValidator _subject = new();

    [Test]
    public async Task ValidateAsync_AsTheyStart_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new DebtPayoffSettings(), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments(-1)]
    [Arguments(1_000_001)]
    public async Task ValidateAsync_ExtraOutOfRange_IsInvalid(int extra)
    {
        // Arrange
        DebtPayoffSettings settings = new() { Extra = extra };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(DebtPayoffSettings.Extra)]);
    }

    [Test]
    public async Task ValidateAsync_NotAStrategy_IsInvalid()
    {
        // Arrange
        DebtPayoffSettings settings = new() { Strategy = (PayoffStrategy)9 };

        // Act
        ValidationResult result = await _subject.ValidateAsync(settings, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(DebtPayoffSettings.Strategy)]);
    }
}
