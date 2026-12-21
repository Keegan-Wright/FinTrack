using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Domain.Dashboard;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Dashboard;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Dashboard;

/// <summary>
/// Each user's dashboard layout, kept by card name.
/// </summary>
public class DashboardLayoutServiceTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam));

    [Test]
    public async Task Get_NoneSaved_IsEmpty()
    {
        // Act
        DashboardCards layout = await Layouts(Sam).GetLayoutAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(layout.Order).IsEmpty();
            await Assert.That(layout.Hidden).IsEmpty();
        }
    }

    [Test]
    public async Task Save_ThenGet_GivesItBack()
    {
        // Arrange
        DashboardCards chosen = new()
        {
            Order = [DashboardCard.Budgets, DashboardCard.Summary, DashboardCard.NetWorth],
            Hidden = [DashboardCard.NetWorth]
        };

        // Act
        DashboardCards returned = await Layouts(Sam).SaveLayoutAsync(chosen, CancellationToken);
        DashboardCards read = await Layouts(Sam).GetLayoutAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(returned.Order).IsEquivalentTo(chosen.Order, CollectionOrdering.Matching);
            await Assert.That(read.Order).IsEquivalentTo(chosen.Order, CollectionOrdering.Matching);
            await Assert.That(read.Hidden).IsEquivalentTo([DashboardCard.NetWorth]);
        }
    }

    [Test]
    public async Task Save_Again_ReplacesTheLayout()
    {
        // Arrange
        await Layouts(Sam).SaveLayoutAsync(new DashboardCards
        {
            Order = [DashboardCard.Budgets, DashboardCard.Summary],
            Hidden = [DashboardCard.Summary]
        }, CancellationToken);

        // Act
        await Layouts(Sam).SaveLayoutAsync(new DashboardCards { Order = [DashboardCard.Summary] }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<DashboardLayout> layouts = await context.DashboardLayouts.ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(layouts).HasSingleItem();
            await Assert.That(layouts[0].Order).IsEquivalentTo(["Summary"]);
            await Assert.That(layouts[0].Hidden).IsEmpty();
        }
    }

    [Test]
    public async Task Get_CardTheAppNoLongerHas_IsLeftOut()
    {
        // Arrange, a card kept by a name since removed
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            DashboardLayout layout = new(Scenario.UserMappings[Sam]);
            layout.Arrange(["Budgets", "RemovedCard", "Summary"], ["RemovedCard"]);
            context.DashboardLayouts.Add(layout);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        DashboardCards read = await Layouts(Sam).GetLayoutAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Order).IsEquivalentTo([DashboardCard.Budgets, DashboardCard.Summary],
                CollectionOrdering.Matching);

            await Assert.That(read.Hidden).IsEmpty();
        }
    }

    [Test]
    public async Task Reset_GoesBackToNone_OnlyForThatUser()
    {
        // Arrange
        DashboardCards chosen = new() { Order = [DashboardCard.Budgets] };
        await Layouts(Sam).SaveLayoutAsync(chosen, CancellationToken);
        await Layouts(Alex).SaveLayoutAsync(chosen, CancellationToken);

        // Act
        await Layouts(Sam).ResetLayoutAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((await Layouts(Sam).GetLayoutAsync(CancellationToken)).Order).IsEmpty();

            await Assert.That((await Layouts(Alex).GetLayoutAsync(CancellationToken)).Order)
                .IsEquivalentTo([DashboardCard.Budgets]);
        }
    }

    private DashboardLayoutService Layouts(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<DashboardLayoutService>.Instance);
}
