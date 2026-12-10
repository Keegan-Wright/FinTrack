using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Tests.Unit.Domain.Debts;

[Category("Domain")]
public class DebtMortgageTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateOnly DealEnds = new(2027, 3, 1);

    [Test]
    public async Task MakeMortgage_OnAProperty_SaysSoWithItsDealEnd()
    {
        // Arrange
        Debt debt = Mortgage();
        Asset home = Asset(AssetKind.Property);

        // Act
        debt.MakeMortgage(DealEnds, home);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(debt.IsMortgage).IsTrue();
            await Assert.That(debt.DealEndsOn).IsEqualTo(DealEnds);
            await Assert.That(debt.PropertyId).IsEqualTo(home.Id);
        }
    }

    [Test]
    public async Task MakeMortgage_OnAnAssetThatIsntAProperty_Throws() =>
        await Assert.That(() => Mortgage().MakeMortgage(DealEnds, Asset(AssetKind.Pension)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task MakeNotAMortgage_ForgetsItsDealEndAndProperty()
    {
        // Arrange
        Debt debt = Mortgage();
        debt.MakeMortgage(DealEnds, Asset(AssetKind.Property));

        // Act
        debt.MakeNotAMortgage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(debt.IsMortgage).IsFalse();
            await Assert.That(debt.DealEndsOn).IsNull();
            await Assert.That(debt.PropertyId).IsNull();
        }
    }

    [Test]
    public async Task UnlinkProperty_OnlyThatProperty_AndItStaysAMortgage()
    {
        // Arrange
        Asset home = Asset(AssetKind.Property);
        Debt debt = Mortgage();
        debt.MakeMortgage(DealEnds, home);

        // Act
        bool other = debt.UnlinkProperty(Guid.NewGuid());
        bool unlinked = debt.UnlinkProperty(home.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(other).IsFalse();
            await Assert.That(unlinked).IsTrue();
            await Assert.That(debt.PropertyId).IsNull();
            await Assert.That(debt.IsMortgage).IsTrue();
            await Assert.That(debt.DealEndsOn).IsEqualTo(DealEnds);
        }
    }

    private static Debt Mortgage() =>
        new(UserId, "Mortgage", "Lender", 200_000m, new DateOnly(2022, 3, 1), 4.5m, 1_100m);

    private static Asset Asset(AssetKind kind) =>
        new(UserId, "Home", kind, 250_000m, new DateOnly(2026, 1, 1), null);
}
