using FinanceTracker.Domain.TaxYears;

namespace FinanceTracker.Tests.Unit.Domain.TaxYears;

[Category("Domain")]
public class TaxYearSettingsTests
{
    [Test]
    public async Task New_HasTodaysUkAllowances()
    {
        // Act
        TaxYearSettings settings = new(Guid.NewGuid());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.IsaAllowance).IsEqualTo(20_000m);
            await Assert.That(settings.SavingsAllowance).IsEqualTo(1_000m);
        }
    }

    [Test]
    public async Task ChangeAllowances_KeepsBoth()
    {
        // Arrange
        TaxYearSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeAllowances(25_000m, 500m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.IsaAllowance).IsEqualTo(25_000m);
            await Assert.That(settings.SavingsAllowance).IsEqualTo(500m);
        }
    }

    [Test]
    public async Task ChangeAllowances_NoSavingsAllowance_IsAllowed()
    {
        // Arrange
        TaxYearSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeAllowances(20_000m, 0m);

        // Assert
        await Assert.That(settings.SavingsAllowance).IsEqualTo(0m);
    }

    [Test]
    [Arguments(-1, 0)]
    [Arguments(0, -1)]
    public async Task ChangeAllowances_BelowNothing_Throws(int isa, int savings)
    {
        // Arrange
        TaxYearSettings settings = new(Guid.NewGuid());

        // Act, Assert
        await Assert.That(() => settings.ChangeAllowances(isa, savings)).Throws<ArgumentOutOfRangeException>();
    }
}
