using FinanceTracker.Client.Components.PaydayAllocations;
using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Client.PaydayAllocations;

public class PaydayAllocationTextTests
{
    [Test]
    public async Task Heading_PayStillExpected_SaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        AllocatedPayday payday = new() { PayDay = new DateOnly(2026, 11, 25), Amount = 2_400m, IsExpected = true };

        // Act & Assert
        await Assert.That(PaydayAllocationText.Heading(payday)).IsEqualTo("Payday 25 November · £2,400.00 expected");
    }

    [Test]
    [Arguments(AllocationBasis.Pay, "Your pay into Current account")]
    [Arguments(AllocationBasis.FixedAmount, "£2,000.00 moved into Current account each payday")]
    [Arguments(AllocationBasis.AllMoneyIn, "Everything paid into Current account on payday")]
    public async Task Source_SaysWhereTheMoneyComesFrom(AllocationBasis basis, string expected)
    {
        // Arrange
        using CultureScope culture = new();
        YourPaydayAllocation allocation = new()
        {
            AccountName = "Current account", Basis = basis,
            FixedAmount = basis == AllocationBasis.FixedAmount ? 2_000m : null
        };

        // Act & Assert
        await Assert.That(PaydayAllocationText.Source(allocation)).IsEqualTo(expected);
    }

    [Test]
    public async Task Source_MovedIn_SaysFromWhere()
    {
        // Arrange
        YourPaydayAllocation allocation = new()
        {
            AccountName = "Spending", Basis = AllocationBasis.MovedIn, FromAccountId = Guid.NewGuid(),
            FromAccountName = "Joint"
        };

        // Act & Assert
        await Assert.That(PaydayAllocationText.Source(allocation))
            .IsEqualTo("Money moved into Spending from Joint this pay period");
    }

    [Test]
    public async Task Source_AccountGone_SaysSo()
    {
        // Arrange
        YourPaydayAllocation allocation = new() { AccountName = "Current account", IsAccountMissing = true };

        // Act & Assert
        await Assert.That(PaydayAllocationText.Source(allocation)).IsEqualTo("Your pay into an account that's gone");
    }

    [Test]
    public async Task LeftToAssign_WhatsLeftLine_CountsAsLeftToAssign()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string text = PaydayAllocationText.LeftToAssign(YourPaydayAllocationsTests.SetUp().Payday!);

        // Assert
        await Assert.That(text)
            .IsEqualTo("£2,400.00 coming in this payday, £800.00 assigned, £1,600.00 left to assign.");
    }

    [Test]
    public async Task LeftToAssign_Short_SaysHowShort()
    {
        // Arrange
        using CultureScope culture = new();
        AllocatedPayday payday = new() { Amount = 1_000m, ShortBy = 250m };

        // Act & Assert
        await Assert.That(PaydayAllocationText.LeftToAssign(payday))
            .IsEqualTo("£1,000.00 coming in this payday, £250.00 short of what your lines ask.");
    }

    [Test]
    public async Task LeftToAssign_AllGivenAJob_SaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        AllocatedPayday payday = new()
        {
            Amount = 500m,
            Lines = [new AllocatedPaydayLine { Kind = AllocationLineKind.Bills, Asked = 500m, Given = 500m }]
        };

        // Act & Assert
        await Assert.That(PaydayAllocationText.LeftToAssign(payday))
            .IsEqualTo("£500.00 coming in this payday, all of it assigned.");
    }

    [Test]
    [Arguments(AllocationAmount.Suggested, null)]
    [Arguments(AllocationAmount.Fixed, "£120.00 set")]
    [Arguments(AllocationAmount.Percent, "12.5%")]
    public async Task AmountSetting_SaysHowTheAmountIsSet(AllocationAmount amount, string? expected)
    {
        // Arrange
        using CultureScope culture = new();

        decimal? value = amount switch
        {
            AllocationAmount.Fixed => 120m,
            AllocationAmount.Percent => 12.5m,
            _ => null
        };

        // Act & Assert
        await Assert.That(PaydayAllocationText.AmountSetting(new PaydayAllocationLine { Amount = amount,
            Value = value }))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments(AllocationLineProgress.Seen, "Seen moving on 2 Nov")]
    [Arguments(AllocationLineProgress.ByHand, "Ticked off on 2 Nov")]
    [Arguments(AllocationLineProgress.Waiting, null)]
    [Arguments(AllocationLineProgress.NothingToMove, null)]
    public async Task Progress_SaysHowFarTheLineHasGot(AllocationLineProgress progress, string? expected)
    {
        // Arrange
        using CultureScope culture = new();
        AllocatedPaydayLine line = new() { Progress = progress, DoneOn = new DateOnly(2026, 11, 2) };

        // Act & Assert
        await Assert.That(PaydayAllocationText.Progress(line)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0, "All moved")]
    [Arguments(1, "1 line to move")]
    [Arguments(3, "3 lines to move")]
    public async Task ToMove_CountsTheLinesWaiting(int waiting, string expected)
    {
        // Arrange, a line staying put is never counted
        AllocatedPayday payday = new()
        {
            Lines =
            [
                .. Enumerable.Range(0, waiting).Select(static _ => new AllocatedPaydayLine()),
                new AllocatedPaydayLine { Progress = AllocationLineProgress.NothingToMove }
            ]
        };

        // Act & Assert
        await Assert.That(PaydayAllocationText.ToMove(payday)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Pension", "Into Pension")]
    [Arguments(null, "Into an asset you can't change")]
    public async Task IntoAsset_NamesTheAsset(string? name, string expected) =>
        await Assert.That(PaydayAllocationText.IntoAsset(name)).IsEqualTo(expected);
}
