using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveBackupSettingsValidatorTests : UnitTestBase
{
    private readonly SaveBackupSettingsValidator _subject = new();

    [Test]
    public async Task ValidateAsync_NoNewPassword_IsValid()
    {
        // Act, keeping the saved password
        ValidationResult result = await _subject.ValidateAsync(new SaveBackupSettings(), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_LongEnoughAndMatching_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(WithPassword(new string('a', 16)), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("", "Enter a password")]
    [Arguments("short", BackupPasswordRules.TooShort)]
    public async Task ValidateAsync_PasswordOutsideTheRules_SaysWhy(string password, string expected)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(WithPassword(password), CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains(expected);
    }

    [Test]
    public async Task ValidateAsync_PasswordsDiffer_SaysSo()
    {
        // Arrange
        SaveBackupSettings request = WithPassword(new string('a', 16));
        request.ConfirmPassword = new string('b', 16);

        // Act
        ValidationResult result = await _subject.ValidateAsync(request, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("The passwords don't match");
    }

    [Test]
    [Arguments(BackupKeepRules.Minimum - 1)]
    [Arguments(BackupKeepRules.Maximum + 1)]
    public async Task ValidateAsync_KeepOutsideTheRules_IsInvalid(int keep)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveBackupSettings { Keep = keep },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .Contains(nameof(SaveBackupSettings.Keep));
    }

    [Test]
    public async Task ValidateAsync_UnknownFrequency_IsInvalid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new SaveBackupSettings { Frequency = (BackupFrequency)9 }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }

    private static SaveBackupSettings WithPassword(string password) =>
        new() { Password = password, ConfirmPassword = password };
}
