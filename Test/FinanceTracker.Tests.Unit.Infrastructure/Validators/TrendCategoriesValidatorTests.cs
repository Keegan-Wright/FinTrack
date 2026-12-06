using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class TrendCategoriesValidatorTests : UnitTestBase
{
    private readonly TrendCategoriesValidator _subject = new();

    [Test]
    [Arguments(1)]
    [Arguments(12)]
    public async Task ValidateAsync_OneToTwelveMonths_IsValid(int months) =>
        await Assert.That((await _subject.ValidateAsync(new TrendCategories { AverageMonths = months },
            CancellationToken)).IsValid).IsTrue();

    [Test]
    [Arguments(0)]
    [Arguments(13)]
    public async Task ValidateAsync_OutsideOneToTwelve_SaysSo(int months)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new TrendCategories { AverageMonths = months },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(["Between 1 and 12 months"]);
    }
}
