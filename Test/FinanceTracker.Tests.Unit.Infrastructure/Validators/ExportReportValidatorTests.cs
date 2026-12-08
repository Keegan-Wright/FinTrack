using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ExportReportValidatorTests : UnitTestBase
{
    private readonly ExportReportValidator _subject = new();

    [Test]
    public async Task ValidateAsync_AsThePageSends_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new ExportReport
        {
            AverageMonths = 12, Month = new DateOnly(2026, 11, 1), AgainstMonth = new DateOnly(2026, 10, 1)
        }, CancellationToken)).IsValid).IsTrue();

    [Test]
    public async Task ValidateAsync_AverageOutsideOneToTwelve_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ExportReport { AverageMonths = 13 },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(["Between 1 and 12 months"]);
    }

    [Test]
    public async Task ValidateAsync_TheSameMonthTwice_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ExportReport
        {
            Month = new DateOnly(2026, 11, 1), AgainstMonth = new DateOnly(2026, 11, 20)
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose two different months"]);
    }
}
