using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastScenarioTests
{
    private static readonly ScenarioChange Spend =
        new(ScenarioChangeKind.OneOffSpend, null, 100m, new DateOnly(2026, 12, 20), "Sofa");

    [Test]
    public async Task New_KeepsItsTrimmedNameAndChanges()
    {
        // Act
        ForecastScenario scenario = new(Guid.NewGuid(), "  Sofa  ", [Spend]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(scenario.Name).IsEqualTo("Sofa");
            await Assert.That(scenario.Changes).IsEquivalentTo([Spend]);
        }
    }

    [Test]
    public async Task Change_ReplacesItsNameAndChanges()
    {
        // Arrange
        ForecastScenario scenario = new(Guid.NewGuid(), "Sofa", [Spend]);
        ScenarioChange pay = new(ScenarioChangeKind.ChangePay, null, 2_000m, new DateOnly(2027, 1, 1), null);

        // Act
        scenario.Change("Pay rise", [pay]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(scenario.Name).IsEqualTo("Pay rise");
            await Assert.That(scenario.Changes).IsEquivalentTo([pay]);
        }
    }

    [Test]
    public async Task New_NoName_IsRefused() =>
        await Assert.That(() => new ForecastScenario(Guid.NewGuid(), "  ", [Spend])).Throws<DomainRuleException>();

    [Test]
    public async Task New_NoChanges_IsRefused() =>
        await Assert.That(() => new ForecastScenario(Guid.NewGuid(), "Nothing", [])).Throws<DomainRuleException>();

    [Test]
    public async Task New_TooManyChanges_IsRefused() =>
        await Assert.That(() => new ForecastScenario(Guid.NewGuid(), "Lots",
                Enumerable.Repeat(Spend, ForecastScenario.MaximumChanges + 1)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task New_NameTooLong_IsRefused() =>
        await Assert.That(() => new ForecastScenario(Guid.NewGuid(),
                new string('a', ForecastScenario.MaximumNameLength + 1), [Spend]))
            .Throws<DomainRuleException>();
}
