using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ChangeKeepAtLeastValidatorTests : UnitTestBase
{
    private readonly ChangeKeepAtLeastValidator _subject = new();

    [Test]
    [Arguments(0)]
    [Arguments(250.5)]
    public async Task ValidateAsync_ZeroOrMore_IsValid(double amount)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ChangeKeepAtLeast { Amount = (decimal)amount },
            CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_LessThanZero_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ChangeKeepAtLeast { Amount = -1m },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("An amount must be 0 or more");
    }
}
