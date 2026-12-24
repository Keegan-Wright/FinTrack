using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Tests.Unit.Domain.Debts;

[Category("Domain")]
public class DebtPayoffSettingsTests
{
    [Test]
    public async Task New_StartsAvalancheWithNoExtraAndNoMortgages()
    {
        // Act
        DebtPayoffSettings settings = new(Guid.NewGuid());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.Strategy).IsEqualTo(PayoffStrategy.Avalanche);
            await Assert.That(settings.Extra).IsEqualTo(0m);
            await Assert.That(settings.IncludeMortgages).IsFalse();
        }
    }

    [Test]
    public async Task Change_KeepsWhatWasChosen()
    {
        // Arrange
        DebtPayoffSettings settings = new(Guid.NewGuid());

        // Act
        settings.Change(PayoffStrategy.Snowball, 150m, includeMortgages: true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.Strategy).IsEqualTo(PayoffStrategy.Snowball);
            await Assert.That(settings.Extra).IsEqualTo(150m);
            await Assert.That(settings.IncludeMortgages).IsTrue();
        }
    }

    [Test]
    [Arguments(-1)]
    [Arguments(1_000_001)]
    public async Task Change_ExtraOutOfRange_Throws(int extra)
    {
        // Arrange
        DebtPayoffSettings settings = new(Guid.NewGuid());

        // Act and assert
        await Assert.That(() => settings.Change(PayoffStrategy.Avalanche, extra, includeMortgages: false))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Change_NotAStrategy_Throws()
    {
        // Arrange
        DebtPayoffSettings settings = new(Guid.NewGuid());

        // Act and assert
        await Assert.That(() => settings.Change((PayoffStrategy)9, 0m, includeMortgages: false))
            .Throws<ArgumentOutOfRangeException>();
    }
}
