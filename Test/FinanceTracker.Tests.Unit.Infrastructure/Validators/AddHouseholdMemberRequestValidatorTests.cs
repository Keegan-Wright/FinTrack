using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class AddHouseholdMemberRequestValidatorTests : UnitTestBase
{
    private readonly AddHouseholdMemberRequestValidator _subject = new();

    [Test]
    public async Task ValidateAsync_ValidationSuccess()
    {
        // Arrange
        var testModel = new AddHouseholdMember()
        {
            FirstName = "Test",
            LastName = "User",
            MonthlyIncome = 100M
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(testModel, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.IsValid).IsTrue();
            await Assert.That(result.Errors).Count().IsEqualTo(0);
        }
    }

    [Test]
    public async Task ValidateAsync_ZeroIncome_ValidationSuccess()
    {
        // Arrange
        var testModel = new AddHouseholdMember()
        {
            FirstName = "Test",
            LastName = "User",
            MonthlyIncome = 0M
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(testModel, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.IsValid).IsTrue();
            await Assert.That(result.Errors).Count().IsEqualTo(0);
        }
    }

    [Test]
    public async Task ValidateAsync_ContainsError_ValidationError()
    {
        // Arrange
        var testModel = new AddHouseholdMember()
        {
            FirstName = string.Empty,
            LastName = string.Empty,
            MonthlyIncome = -1M
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(testModel, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.IsValid).IsFalse();
            await Assert.That(result.Errors).Count().IsEqualTo(3);

            await Assert
                .That(result.Errors.First(x => x.PropertyName == nameof(AddHouseholdMember.FirstName))
                    .ErrorMessage).IsEqualTo("First Name is required");

            await Assert
                .That(result.Errors.First(x => x.PropertyName == nameof(AddHouseholdMember.LastName))
                    .ErrorMessage).IsEqualTo("Last Name is required");

            await Assert
                .That(result.Errors.First(x => x.PropertyName == nameof(AddHouseholdMember.MonthlyIncome))
                    .ErrorMessage).IsEqualTo("Monthly income must be 0 or more");
        }
    }
}
