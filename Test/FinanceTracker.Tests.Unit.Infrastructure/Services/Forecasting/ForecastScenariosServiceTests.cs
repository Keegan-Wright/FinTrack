using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Infrastructure.Forecasting;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Forecasting;

public class ForecastScenariosServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "other";

    [Before(Test)]
    public async Task SetUpAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername));

    [Test]
    public async Task AddScenarioAsync_SavesItsNameAndChanges()
    {
        // Act
        ForecastScenario added = await BuildSubject(Username).AddScenarioAsync(Save("  Drop subscriptions  "),
            CancellationToken);

        List<ForecastScenario> listed = await BuildSubject(Username).GetScenariosAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        ScenarioChange change = listed.Single().Changes.Single();

        using (Assert.Multiple())
        {
            await Assert.That(added.Name).IsEqualTo("Drop subscriptions");
            await Assert.That(listed.Single().Id).IsEqualTo(added.Id);
            await Assert.That(change.Kind).IsEqualTo(ScenarioChangeKind.OneOffSpend);
            await Assert.That(change.Amount).IsEqualTo(250m);
            await Assert.That(change.On).IsEqualTo(new DateOnly(2026, 12, 20));
            await Assert.That(change.Name).IsEqualTo("Sofa");
        }
    }

    [Test]
    public async Task GetScenariosAsync_ListsOnlyTheirOwn_ByName()
    {
        // Arrange
        await BuildSubject(Username).AddScenarioAsync(Save("Second"), CancellationToken);
        await BuildSubject(Username).AddScenarioAsync(Save("first"), CancellationToken);
        await BuildSubject(OtherUsername).AddScenarioAsync(Save("Theirs"), CancellationToken);

        // Act
        List<ForecastScenario> listed = await BuildSubject(Username).GetScenariosAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(listed.Select(static x => x.Name)).IsEquivalentTo(["first", "Second"]);
    }

    [Test]
    public async Task UpdateScenarioAsync_RenamesItAndReplacesItsChanges()
    {
        // Arrange
        ForecastScenario added = await BuildSubject(Username).AddScenarioAsync(Save("Before"), CancellationToken);
        SaveForecastScenario update = new()
        {
            Name = "After",
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.ChangePay, Amount = 2_000m, On = new DateOnly(2027, 1, 1)
                }
            ]
        };

        // Act
        ForecastScenario updated = await BuildSubject(Username).UpdateScenarioAsync(added.Id, update,
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.Name).IsEqualTo("After");
            await Assert.That(updated.Changes.Single().Kind).IsEqualTo(ScenarioChangeKind.ChangePay);
        }
    }

    [Test]
    public async Task DeleteScenarioAsync_TakesItAway()
    {
        // Arrange
        ForecastScenario added = await BuildSubject(Username).AddScenarioAsync(Save("Gone"), CancellationToken);

        // Act
        await BuildSubject(Username).DeleteScenarioAsync(added.Id, CancellationToken);

        // Assert
        await Assert.That(await BuildSubject(Username).GetScenariosAsync(CancellationToken)
            .ToListAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task UpdateScenarioAsync_SomeoneElses_IsNotFound()
    {
        // Arrange
        ForecastScenario theirs = await BuildSubject(OtherUsername).AddScenarioAsync(Save("Theirs"),
            CancellationToken);

        // Act, Assert
        await Assert.That(() => BuildSubject(Username).UpdateScenarioAsync(theirs.Id, Save("Mine"), CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task DeleteScenarioAsync_SomeoneElses_IsNotFound()
    {
        // Arrange
        ForecastScenario theirs = await BuildSubject(OtherUsername).AddScenarioAsync(Save("Theirs"),
            CancellationToken);

        // Act, Assert
        await Assert.That(() => BuildSubject(Username).DeleteScenarioAsync(theirs.Id, CancellationToken))
            .Throws<NotFoundException>();
    }

    private static SaveForecastScenario Save(string name) => new()
    {
        Name = name,
        Changes =
        [
            new ScenarioChange
            {
                Kind = ScenarioChangeKind.OneOffSpend, Amount = 250m, On = new DateOnly(2026, 12, 20), Name = "Sofa"
            }
        ]
    };

    private ForecastScenariosService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ForecastScenariosService>.Instance);
}
