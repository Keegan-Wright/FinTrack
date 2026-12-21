using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveEmergencyPackValidatorTests : UnitTestBase
{
    private readonly SaveEmergencyPackValidator _subject = new();

    [Test]
    public async Task ValidateAsync_Empty_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveEmergencyPack(), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_ContactWithOnlyAName_IsValid()
    {
        // Arrange
        SaveEmergencyPack pack = new() { Contacts = [new PackContact { Name = "Jane Doe" }] };

        // Act
        ValidationResult result = await _subject.ValidateAsync(pack, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_ContactWithoutAName_IsInvalid()
    {
        // Arrange
        SaveEmergencyPack pack = new() { Contacts = [new PackContact { Role = "Executor" }] };

        // Act
        ValidationResult result = await _subject.ValidateAsync(pack, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("Name is required");
    }

    [Test]
    public async Task ValidateAsync_EmailThatIsNotOne_IsInvalid()
    {
        // Arrange
        SaveEmergencyPack pack = new() { Contacts = [new PackContact { Name = "Jane Doe", Email = "not an email" }] };

        // Act
        ValidationResult result = await _subject.ValidateAsync(pack, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .Contains("That doesn't look like an email address");
    }

    [Test]
    public async Task ValidateAsync_TooManyContacts_IsInvalid()
    {
        // Arrange
        SaveEmergencyPack pack = new()
        {
            Contacts = Enumerable.Range(0, SaveEmergencyPackValidator.MaxContacts + 1)
                .Select(static x => new PackContact { Name = $"Person {x}" })
                .ToList()
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(pack, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .Contains(nameof(SaveEmergencyPack.Contacts));
    }

    [Test]
    public async Task ValidateAsync_NotesTooLong_IsInvalid()
    {
        // Arrange
        SaveEmergencyPack pack = new() { Notes = new string('a', SaveEmergencyPackValidator.MaxNotesLength + 1) };

        // Act
        ValidationResult result = await _subject.ValidateAsync(pack, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName)).Contains(nameof(SaveEmergencyPack.Notes));
    }
}
