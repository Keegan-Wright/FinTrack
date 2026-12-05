using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ScenarioChangeValidatorTests : UnitTestBase
{
    private readonly ScenarioChangeValidator _subject = new();

    [Test]
    [Arguments(ScenarioChangeKind.CancelBill, "Choose a bill")]
    [Arguments(ScenarioChangeKind.MoreToGoal, "Choose a savings goal")]
    [Arguments(ScenarioChangeKind.MoreToDebt, "Choose a debt")]
    public async Task ValidateAsync_NothingChosen_SaysWhatToChoose(ScenarioChangeKind kind, string message)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange { Kind = kind, Amount = 10m },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains(message);
    }

    [Test]
    [Arguments(ScenarioChangeKind.MoreToGoal)]
    [Arguments(ScenarioChangeKind.MoreToDebt)]
    [Arguments(ScenarioChangeKind.OneOffSpend)]
    public async Task ValidateAsync_NoAmount_SaysItMustBeMore(ScenarioChangeKind kind)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = kind, TargetId = Guid.NewGuid(), On = new DateOnly(2026, 12, 20)
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("An amount must be more than 0");
    }

    [Test]
    [Arguments(ScenarioChangeKind.ChangePay)]
    [Arguments(ScenarioChangeKind.OneOffSpend)]
    public async Task ValidateAsync_NoDay_SaysToChooseOne(ScenarioChangeKind kind)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange { Kind = kind, Amount = 10m },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("Choose a day");
    }

    [Test]
    public async Task ValidateAsync_NewBillWithoutHowOften_SaysToChoose()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = ScenarioChangeKind.NewBill, Amount = 30m, On = new DateOnly(2027, 1, 1)
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("Choose how often it's paid");
    }

    [Test]
    public async Task ValidateAsync_LoanWithoutRepaymentsOrMonths_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = ScenarioChangeKind.TakeLoan, Amount = 5_000m, On = new DateOnly(2027, 1, 1)
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["A repayment must be more than 0", "Repay it over 1 month or more"]);
    }

    [Test]
    public async Task ValidateAsync_LoanInFull_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = ScenarioChangeKind.TakeLoan, Amount = 5_000m, On = new DateOnly(2027, 1, 1), Repayment = 250m,
            Months = 24, Deposit = 0m
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_PayOfNothing_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = ScenarioChangeKind.ChangePay, Amount = 0m, On = new DateOnly(2027, 1, 1)
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_CancelBillChosen_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ScenarioChange
        {
            Kind = ScenarioChangeKind.CancelBill, TargetId = Guid.NewGuid()
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }
}
