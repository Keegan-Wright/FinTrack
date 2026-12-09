using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Tests.Unit.Domain.Debts;

[Category("Domain")]
public class LoanToValueTests
{
    [Test]
    public async Task Of_SaysThePercentAndWhatReachesTheNextBandDown()
    {
        // Act
        LoanToValue loanToValue = LoanToValue.Of(191_000m, 250_000m)!;

        // Assert
        await Assert.That(loanToValue).IsEqualTo(new LoanToValue(76.4m, 75, 3_500m));
    }

    [Test]
    public async Task Of_ExactlyAtABand_IsInIt_SoTheNextIsTheOneBelow() =>
        await Assert.That(LoanToValue.Of(187_500m, 250_000m)).IsEqualTo(new LoanToValue(75m, 60, 37_500m));

    [Test]
    public async Task Of_AboveTheHighestBand_AimsForIt() =>
        await Assert.That(LoanToValue.Of(245_000m, 250_000m)).IsEqualTo(new LoanToValue(98m, 95, 7_500m));

    [Test]
    [Arguments(150_000)]
    [Arguments(0)]
    [Arguments(-10)]
    public async Task Of_InTheLowestBand_HasNoBandToReach(int owed)
    {
        // Act
        LoanToValue loanToValue = LoanToValue.Of(owed, 250_000m)!;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(loanToValue.NextBand).IsNull();
            await Assert.That(loanToValue.ToNextBand).IsNull();
            await Assert.That(loanToValue.Percent).IsEqualTo(Math.Max(0, owed) / 2_500m);
        }
    }

    [Test]
    public async Task Of_ToTheNextBand_RoundsUpToThePenny() =>
        await Assert.That(LoanToValue.Of(100_000.005m, 125_000m)).IsEqualTo(new LoanToValue(80m, 80, 0.01m));

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task Of_APropertyWorthNothing_HasNone(int value) =>
        await Assert.That(LoanToValue.Of(1_000m, value)).IsNull();
}
