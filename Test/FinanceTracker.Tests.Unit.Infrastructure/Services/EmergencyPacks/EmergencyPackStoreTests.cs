using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.EmergencyPacks;

/// <summary>
/// What each user adds to their "if something happens to me" pack, kept apart from everyone else's.
/// </summary>
public class EmergencyPackStoreTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam));

    [Test]
    public async Task GetAsync_NothingSaved_IsEmpty()
    {
        // Act
        EmergencyPack pack = await Store(Alex).GetAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pack.Notes).IsNull();
            await Assert.That(pack.Contacts).IsEmpty();
            await Assert.That(pack.LastMadeOn).IsNull();
        }
    }

    [Test]
    public async Task SaveAsync_ThenAgain_KeepsTheLatestOnlyForThatUser()
    {
        // Arrange
        await Store(Alex).SaveAsync(new SaveEmergencyPack
        {
            Notes = "First",
            Contacts = [new PackContact { Name = "Old contact" }]
        }, CancellationToken);

        // Act
        await Store(Alex).SaveAsync(new SaveEmergencyPack
        {
            Notes = "  The will is with the solicitor  ",
            Contacts =
            [
                new PackContact { Name = "Jane Doe", Role = "Solicitor", Phone = "01234 567890" },
                new PackContact { Name = "Sam Taylor", Email = "sam@example.test" }
            ]
        }, CancellationToken);

        // Assert
        EmergencyPack alexs = await Store(Alex).GetAsync(CancellationToken);
        EmergencyPack sams = await Store(Sam).GetAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(alexs.Notes).IsEqualTo("The will is with the solicitor");
            await Assert.That(alexs.Contacts.Select(static x => x.Name)).IsEquivalentTo(["Jane Doe", "Sam Taylor"]);
            await Assert.That(alexs.Contacts[0].Phone).IsEqualTo("01234 567890");
            await Assert.That(sams.Notes).IsNull();
            await Assert.That(sams.Contacts).IsEmpty();
            await Assert.That(await CountAsync()).IsEqualTo(1);
        }
    }

    private async Task<int> CountAsync()
    {
        await using FinanceTrackerContext context =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return context.EmergencyPacks.Count();
    }

    private EmergencyPackStore Store(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<EmergencyPackStore>.Instance);
}
