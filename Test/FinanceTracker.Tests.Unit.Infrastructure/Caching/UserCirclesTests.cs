using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

/// <summary>
/// Alex, Sam, Chris and Dana, connected in different ways in each test.
/// </summary>
public class UserCirclesTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";
    private const string Chris = "chris";
    private const string Dana = "dana";

    private static readonly DateTime LinkedAt = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Alex))
            .Do(s => s.UserScenario.WithUser(Sam))
            .Do(s => s.UserScenario.WithUser(Chris))
            .Do(s => s.UserScenario.WithUser(Dana));

    [Test]
    public async Task ForAsync_NobodyConnected_IsJustTheUser()
    {
        // Act
        HashSet<Guid> circle = await CircleOfAsync(Alex);

        // Assert
        await Assert.That(circle).IsEquivalentTo([User(Alex)]);
    }

    [Test]
    public async Task ForAsync_Linked_HasBothWhoeverInvited()
    {
        // Arrange
        await LinkAsync(Sam, Alex);

        // Act
        HashSet<Guid> alexs = await CircleOfAsync(Alex);
        HashSet<Guid> sams = await CircleOfAsync(Sam);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(alexs).IsEquivalentTo([User(Alex), User(Sam)]);
            await Assert.That(sams).IsEquivalentTo([User(Alex), User(Sam)]);
        }
    }

    [Test]
    public async Task ForAsync_LinkedThroughSomeoneElse_HasThemTooButNotStrangers()
    {
        // Arrange, Alex and Chris both linked with Sam only
        await LinkAsync(Alex, Sam);
        await LinkAsync(Sam, Chris);

        // Act
        HashSet<Guid> circle = await CircleOfAsync(Alex);

        // Assert
        await Assert.That(circle).IsEquivalentTo([User(Alex), User(Sam), User(Chris)]);
    }

    [Test]
    public async Task ForAsync_AHouseholdMemberLinkedToAUser_HasThem()
    {
        // Arrange, Sam in Alex's household
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            HouseholdMember member = new(User(Alex), "Placeholder", "Person", null);
            member.LinkToUser(User(Sam), "Placeholder", "Person");
            context.HouseholdMembers.Add(member);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        HashSet<Guid> sams = await CircleOfAsync(Sam);

        // Assert
        await Assert.That(sams).IsEquivalentTo([User(Alex), User(Sam)]);
    }

    [Test]
    public async Task ForAsync_AJointAccount_HasBothCopiesOwners()
    {
        // Arrange, Alex's and Dana's copies of the same account merged, recorded under Sam and Chris's link so only
        // the joint account connects Alex and Dana
        Guid linkId = await LinkAsync(Sam, Chris);

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-joint", "alex-bank"))
            .Do(s => s.BankConnectionScenario.WithConnection("dana-bank", Dana))
            .Do(s => s.BankAccountScenario.WithAccount("dana-joint", "dana-bank"));

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            context.JointAccounts.Add(new JointAccount(User(Alex), linkId, Scenario.AccountMappings["alex-joint"],
                Scenario.AccountMappings["dana-joint"], LinkedAt));

            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        HashSet<Guid> danas = await CircleOfAsync(Dana);

        // Assert
        await Assert.That(danas).IsEquivalentTo([User(Alex), User(Dana)]);
    }

    private async Task<HashSet<Guid>> CircleOfAsync(string username)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await UserCircles.ForAsync(context, User(username), CancellationToken);
    }

    private async Task<Guid> LinkAsync(string inviter, string invitee)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        UserLink link = new(User(inviter), User(invitee), LinkedAt);
        context.UserLinks.Add(link);
        await context.SaveChangesAsync(CancellationToken);

        return link.Id;
    }

    private Guid User(string username) => Scenario.UserMappings[username];
}
