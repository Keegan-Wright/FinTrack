using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class MoveBudgetMoneyValidatorTests : UnitTestBase
{
    private readonly MoveBudgetMoneyValidator _subject = new();

    [Test]
    public async Task ValidateAsync_TwoBudgetsAndAnAmount_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(Valid(), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NothingFilledIn_IsInvalid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new MoveBudgetMoney(), CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName).Distinct()).IsEquivalentTo(
            [nameof(MoveBudgetMoney.FromBudgetId), nameof(MoveBudgetMoney.ToBudgetId), nameof(MoveBudgetMoney.Amount)]);
    }

    [Test]
    public async Task ValidateAsync_TheSameBudget_IsInvalid()
    {
        // Arrange
        MoveBudgetMoney move = Valid();
        move.ToBudgetId = move.FromBudgetId;

        // Act
        ValidationResult result = await _subject.ValidateAsync(move, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(MoveBudgetMoney.ToBudgetId)]);
    }

    [Test]
    [Arguments(-1)]
    [Arguments(1_000_001)]
    public async Task ValidateAsync_AnAmountOutOfRange_IsInvalid(int amount)
    {
        // Arrange
        MoveBudgetMoney move = Valid();
        move.Amount = amount;

        // Act
        ValidationResult result = await _subject.ValidateAsync(move, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(MoveBudgetMoney.Amount)]);
    }

    [Test]
    public async Task ValidateAsync_ANoteTooLong_IsInvalid()
    {
        // Arrange
        MoveBudgetMoney move = Valid();
        move.Note = new string('a', MoveBudgetMoneyValidator.MostNoteLength + 1);

        // Act
        ValidationResult result = await _subject.ValidateAsync(move, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName))
            .IsEquivalentTo([nameof(MoveBudgetMoney.Note)]);
    }

    private static MoveBudgetMoney Valid() => new()
    {
        FromBudgetId = Guid.CreateVersion7(),
        ToBudgetId = Guid.CreateVersion7(),
        Amount = 30m,
        Note = "Food shop ran over"
    };
}
