using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveForecastScenarioValidatorTests : UnitTestBase
{
    private readonly SaveForecastScenarioValidator _subject = new();

    [Test]
    public async Task ValidateAsync_NamedWithAChange_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveForecastScenario
        {
            Name = "Drop subscriptions", Changes = [Cancel()]
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NoNameOrChanges_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveForecastScenario(), CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Name the what if", "Add a change to try"]);
    }

    [Test]
    public async Task ValidateAsync_TooManyChanges_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveForecastScenario
        {
            Name = "Lots", Changes = [.. Enumerable.Range(0, 21).Select(static _ => Cancel())]
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("A what if can have at most 20 changes");
    }

    [Test]
    public async Task ValidateAsync_AChangeMissingWhatItNeeds_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveForecastScenario
        {
            Name = "Broken", Changes = [new ScenarioChange { Kind = ScenarioChangeKind.CancelBill }]
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Single().ErrorMessage).IsEqualTo("Choose a bill");
    }

    private static ScenarioChange Cancel() =>
        new() { Kind = ScenarioChangeKind.CancelBill, TargetId = Guid.NewGuid(), Name = "Phone" };
}
