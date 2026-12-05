using FinanceTracker.Contracts.Validation;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveYearlyCostGoalValidatorTests : UnitTestBase
{
    private readonly SaveYearlyCostGoalValidator _subject = new();

    [Test]
    public async Task ValidateAsync_ExistingAndNewGoal_SaysNotBoth()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(
            new SaveYearlyCostGoal { SavingsGoalId = Guid.NewGuid(), CreateSavingsGoal = true }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("Choose a goal or make a new one, not both");
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, true)]
    [Arguments(false, false)]
    public async Task ValidateAsync_OneOrNone_IsValid(bool existing, bool create)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveYearlyCostGoal
        {
            SavingsGoalId = existing ? Guid.NewGuid() : null, CreateSavingsGoal = create
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }
}
