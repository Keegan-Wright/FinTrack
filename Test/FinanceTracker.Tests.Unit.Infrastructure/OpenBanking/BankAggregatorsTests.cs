using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure;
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
        TrueLayerAggregator trueLayer =
            new(Substitute.For<ITrueLayerApiService>(), TestOpenBankingConfiguration.TrueLayer);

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

    [Test]
    public async Task For_AKindNotSetUp_Throws()
    {
        // Arrange, TrueLayer without its settings
        TrueLayerAggregator trueLayer = new(Substitute.For<ITrueLayerApiService>(),
            new TrueLayerOpenBankingConfiguration { PublicIpAddress = string.Empty });

        BankAggregators subject = new([trueLayer]);

        // Act
        IBankAggregator Find() => subject.For(BankAggregator.TrueLayer);

        // Assert
        await Assert.That(Find).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Configured_ListsOnlyTheAggregatorsSetUp()
    {
        // Arrange
        IBankAggregator trueLayer = Substitute.For<IBankAggregator>();
        trueLayer.Kind.Returns(BankAggregator.TrueLayer);
        trueLayer.IsConfigured.Returns(false);
        IBankAggregator enableBanking = Substitute.For<IBankAggregator>();
        enableBanking.Kind.Returns(BankAggregator.EnableBanking);
        enableBanking.IsConfigured.Returns(true);

        // Act
        BankAggregators subject = new([trueLayer, enableBanking]);

        // Assert
        await Assert.That(subject.Configured).IsEquivalentTo([BankAggregator.EnableBanking]);
    }
}
