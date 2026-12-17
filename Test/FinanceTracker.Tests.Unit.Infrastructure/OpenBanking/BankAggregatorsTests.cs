using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking;

public class BankAggregatorsTests
{
    [Test]
    public async Task For_AKindItHas_GivesThatAggregator()
    {
        // Arrange
        TrueLayerAggregator trueLayer = new(Substitute.For<ITrueLayerApiService>());
        BankAggregators subject = new([trueLayer]);

        // Act
        IBankAggregator aggregator = subject.For(BankAggregator.TrueLayer);

        // Assert
        await Assert.That(aggregator).IsSameReferenceAs(trueLayer);
    }

    [Test]
    public async Task For_AKindItLacks_Throws()
    {
        // Arrange
        BankAggregators subject = new([]);

        // Act
        IBankAggregator Find() => subject.For(BankAggregator.TrueLayer);

        // Assert
        await Assert.That(Find).Throws<InvalidOperationException>();
    }
}
