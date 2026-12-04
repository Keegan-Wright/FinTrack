using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ChangePaydayLineAmountValidatorTests : UnitTestBase
{
    private readonly ChangePaydayLineAmountValidator _subject = new();

    [Test]
    [Arguments(null)]
    [Arguments(0)]
    [Arguments(120.5)]
    public async Task ValidateAsync_NoneOrZeroOrMore_IsValid(double? amount)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new ChangePaydayLineAmount { Amount = (decimal?)amount }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_LessThanZero_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ChangePaydayLineAmount { Amount = -1m },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("An amount must be 0 or more");
    }
}
