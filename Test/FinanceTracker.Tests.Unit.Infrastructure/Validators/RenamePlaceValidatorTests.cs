using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class RenamePlaceValidatorTests : UnitTestBase
{
    private readonly RenamePlaceValidator _subject = new();

    [Test]
    public async Task ValidateAsync_APlaceAndAName_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new RenamePlace { Place = "Corner Shop", Name = "Local shop" }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("")]
    [Arguments("  ")]
    [Arguments("***")]
    public async Task ValidateAsync_ANameWithoutLettersOrNumbers_SaysSo(string name)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new RenamePlace { Place = "Corner Shop", Name = name }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            ["Enter a name with letters or numbers in"]);
    }

    [Test]
    public async Task ValidateAsync_ANameTooLong_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new RenamePlace { Place = "Corner Shop", Name = new string('a', RenamePlace.MaxNameLength + 1) },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            [$"Use {RenamePlace.MaxNameLength} characters or fewer"]);
    }

    [Test]
    public async Task ValidateAsync_NoPlace_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new RenamePlace { Name = "Local shop" },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(["Choose a place"]);
    }

    [Test]
    public async Task ResetValidator_NoBankName_SaysSo()
    {
        // Act
        ValidationResult result = await new ResetPlaceValidator().ValidateAsync(new ResetPlace(), CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(["Choose a place"]);
    }
}
