using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SavePaydayAllocationValidatorTests : UnitTestBase
{
    private readonly SavePaydayAllocationValidator _subject = new();

    [Test]
    public async Task ValidateAsync_AccountAndSensibleLines_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = Guid.NewGuid(),
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 2_400m,
            Lines =
            [
                new PaydayAllocationLine { Kind = AllocationLineKind.Budget, TargetId = Guid.NewGuid() },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Pension", Amount = AllocationAmount.Percent,
                    Value = 5m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_EverythingMissing_SaysWhatsWrong()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            Basis = AllocationBasis.FixedAmount,
            Lines =
            [
                new PaydayAllocationLine { Kind = AllocationLineKind.Budget },
                new PaydayAllocationLine { Kind = AllocationLineKind.Elsewhere },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Bills, Destination = AllocationDestination.Account,
                    Amount = AllocationAmount.Percent, Value = 150m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage).Distinct()).IsEquivalentTo(
        [
            "Choose the account the money arrives in", "A fixed amount must be more than 0",
            "Only one line can take what's left", "Choose what the line is for", "Name where the money goes",
            "Give an amount or a percentage for money going elsewhere", "Choose the account the money goes to",
            "A percentage must be more than 0 and no more than 100"
        ]);
    }

    [Test]
    public async Task ValidateAsync_MovedInFromTheSameAccount_SaysToChooseAnother()
    {
        // Arrange
        Guid accountId = Guid.NewGuid();

        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = accountId, Basis = AllocationBasis.MovedIn, FromAccountId = accountId
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose another account the money is moved in from"]);
    }

    [Test]
    public async Task ValidateAsync_HouseholdsPayWithoutWhoOrHow_SaysToChoose()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = Guid.NewGuid(), Basis = AllocationBasis.HouseholdPay
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose how you share your costs", "Choose who pays in"]);
    }

    [Test]
    public async Task ValidateAsync_MovingTheRestOnToTheSharedAccount_SaysToChooseAnother()
    {
        // Arrange
        Guid accountId = Guid.NewGuid();

        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = accountId, RestAccountId = accountId, Basis = AllocationBasis.HouseholdPay,
            Sharing = PotSharing.Evenly, Payers = [new PaydayPayer { MemberId = Guid.NewGuid() }]
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Choose another account to move the rest on to"]);
    }

    [Test]
    public async Task ValidateAsync_SomeoneTwiceKeepingLessThanNothing_SaysSo()
    {
        // Arrange
        PaydayPayer payer = new() { MemberId = Guid.NewGuid(), Kept = -1m };

        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = Guid.NewGuid(), Basis = AllocationBasis.HouseholdPay, Sharing = PotSharing.Evenly,
            Payers = [payer, payer]
        }, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["Each person can only be there once", "An amount kept must be 0 or more"]);
    }

    [Test]
    public async Task ValidateAsync_ShownToOthersWhenItsOnlyYourPay_IsRefused()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SavePaydayAllocation
        {
            AccountId = Guid.NewGuid(), Basis = AllocationBasis.Pay, IsShownToPayers = true
        }, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }
}
