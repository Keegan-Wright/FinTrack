using FinanceTracker.Domain.Household;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.HouseholdMembers;

/// <summary>
/// Each user in their own household, added at registration and for those before it at startup.
/// </summary>
public class SelfHouseholdMembersTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Test]
    public async Task EnsureForEveryoneAsync_UsersWithoutOne_AreEachAdded()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Example", "alex@example.com", Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername));

        // Act
        await BuildSubject().EnsureForEveryoneAsync(CancellationToken);

        // Assert
        List<HouseholdMember> members = await MembersAsync();
        HouseholdMember alex = members.Single(x => x.UserId == Scenario.UserMappings[Username]);

        using (Assert.Multiple())
        {
            await Assert.That(members).Count().IsEqualTo(2);
            await Assert.That(members.TrueForAll(static x => x.IsSelf && x.IncomeFollowsPay)).IsTrue();
            await Assert.That((alex.FirstName, alex.LastName)).IsEqualTo(("Alex", "Example"));
        }
    }

    [Test]
    public async Task EnsureForEveryoneAsync_RunTwice_AddsOneEach()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        SelfHouseholdMembers subject = BuildSubject();
        await subject.EnsureForEveryoneAsync(CancellationToken);

        // Act
        await subject.EnsureForEveryoneAsync(CancellationToken);

        // Assert
        await Assert.That(await MembersAsync()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task EnsureForAsync_AddedThemselvesByHand_ThatMemberBecomesThem()
    {
        // Arrange, the income they gave is kept
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Example", "alex@example.com", Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("by-hand", Username,
                static userId => new HouseholdMember(userId, "alex", "EXAMPLE", 2000m)));

        // Act
        await BuildSubject().EnsureForAsync(Scenario.UserMappings[Username], CancellationToken);

        // Assert
        HouseholdMember self = (await MembersAsync()).Single();

        using (Assert.Multiple())
        {
            await Assert.That(self.Id).IsEqualTo(Scenario.HouseholdMemberMappings["by-hand"]);
            await Assert.That(self.IsSelf).IsTrue();
            await Assert.That(self.IncomeFollowsPay).IsFalse();
            await Assert.That(self.MonthlyIncome).IsEqualTo(2000m);
        }
    }

    [Test]
    public async Task EnsureForAsync_PayAlreadyFound_FillsTheirIncome()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank"))
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "current", new DateOnly(2025, 6, 30)));

        // Act
        await BuildSubject().EnsureForAsync(Scenario.UserMappings[Username], CancellationToken);

        // Assert
        await Assert.That((await MembersAsync()).Single().MonthlyIncome).IsEqualTo(2400m);
    }

    private async Task<List<HouseholdMember>> MembersAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.HouseholdMembers.AsNoTracking().ToListAsync(CancellationToken);
    }

    private SelfHouseholdMembers BuildSubject() =>
        new(DbContextFactory, NullLogger<SelfHouseholdMembers>.Instance);
}
