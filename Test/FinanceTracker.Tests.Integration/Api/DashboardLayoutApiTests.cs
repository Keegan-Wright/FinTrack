using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Integration.Api;

public class DashboardLayoutApiTests : IntegrationTestBase
{
    [Test]
    public async Task SaveGetAndReset_GoThroughTheApi()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IDashboardLayoutService service = ApiFor(user).Get<IDashboardLayoutService>();
        DashboardCards chosen = new()
        {
            Order = [DashboardCard.Budgets, DashboardCard.Summary],
            Hidden = [DashboardCard.Summary]
        };

        // Act
        DashboardCards before = await service.GetLayoutAsync(CancellationToken);
        DashboardCards saved = await service.SaveLayoutAsync(chosen, CancellationToken);
        DashboardCards read = await service.GetLayoutAsync(CancellationToken);
        await service.ResetLayoutAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(before.Order).IsEmpty();
            await Assert.That(saved.Order).IsEquivalentTo(chosen.Order, CollectionOrdering.Matching);
            await Assert.That(read.Order).IsEquivalentTo(chosen.Order, CollectionOrdering.Matching);
            await Assert.That(read.Hidden).IsEquivalentTo([DashboardCard.Summary]);
            await Assert.That((await service.GetLayoutAsync(CancellationToken)).Order).IsEmpty();
        }
    }

    [Test]
    public async Task Save_CardTwice_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IDashboardLayoutService service = ApiFor(user).Get<IDashboardLayoutService>();

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => service.SaveLayoutAsync(
            new DashboardCards { Order = [DashboardCard.Budgets, DashboardCard.Budgets] }, CancellationToken));
    }
}
