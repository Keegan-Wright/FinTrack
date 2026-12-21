using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class DashboardCardsValidatorTests : UnitTestBase
{
    private readonly DashboardCardsValidator _subject = new();

    [Test]
    public async Task ValidateAsync_EachCardOnce_HidingOneInTheOrder_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new DashboardCards
        {
            Order = [DashboardCard.Budgets, DashboardCard.Summary],
            Hidden = [DashboardCard.Summary]
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_Empty_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new DashboardCards(), CancellationToken)).IsValid).IsTrue();

    [Test]
    public async Task ValidateAsync_CardTwice_UnknownCard_OrHidingOneNotInTheOrder_IsInvalid()
    {
        // Act
        ValidationResult twice = await _subject.ValidateAsync(
            new DashboardCards { Order = [DashboardCard.Budgets, DashboardCard.Budgets] }, CancellationToken);

        ValidationResult unknown = await _subject.ValidateAsync(
            new DashboardCards { Order = [(DashboardCard)99] }, CancellationToken);

        ValidationResult notInOrder = await _subject.ValidateAsync(
            new DashboardCards { Order = [DashboardCard.Budgets], Hidden = [DashboardCard.Summary] },
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(twice.IsValid).IsFalse();
            await Assert.That(unknown.IsValid).IsFalse();
            await Assert.That(notInOrder.IsValid).IsFalse();
        }
    }
}
