using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class TagGroupSplitValidatorTests : UnitTestBase
{
    private readonly TagGroupSplitValidator _subject = new();

    [Test]
    [Arguments(50, 30, 20)]
    [Arguments(100, 0, 0)]
    public async Task ValidateAsync_AddingUpTo100_IsValid(int needs, int wants, int savings)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new TagGroupSplit { Needs = needs, Wants = wants, Savings = savings }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NotAddingUpTo100_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new TagGroupSplit { Needs = 50, Wants = 30, Savings = 10 }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            ["The three must add up to 100"]);
    }

    [Test]
    public async Task ValidateAsync_AShareOutside0To100_SaysWhich()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new TagGroupSplit { Needs = 110, Wants = -10, Savings = 0 }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => (x.PropertyName, x.ErrorMessage))).IsEquivalentTo(
            [("Needs", "Between 0 and 100"), ("Wants", "Between 0 and 100")]);
    }
}
