using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class CompareCategoriesValidatorTests : UnitTestBase
{
    private readonly CompareCategoriesValidator _subject = new();

    [Test]
    public async Task ValidateAsync_TwoMonths_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new CompareCategories
        {
            Month = new DateOnly(2026, 11, 1), AgainstMonth = new DateOnly(2025, 11, 1)
        }, CancellationToken)).IsValid).IsTrue();

    [Test]
    public async Task ValidateAsync_NoMonths_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new CompareCategories(), CancellationToken)).IsValid)
            .IsTrue();

    [Test]
    public async Task ValidateAsync_TheSameMonth_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new CompareCategories
        {
            Month = new DateOnly(2026, 11, 1), AgainstMonth = new DateOnly(2026, 11, 20)
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            ["Choose two different months"]);
    }
}
