using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Common;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Sharing;

public class HouseholdViewSwitchTests : ComponentTestBase
{
    private readonly ISharingService _sharingService = Substitute.For<ISharingService>();
    private readonly ApplicationState _applicationState = new();

    public HouseholdViewSwitchTests() => Services.AddSingleton(_sharingService);

    [Test]
    public async Task Render_OffersIncludingHouseholdAndJustMe()
    {
        // Arrange
        _sharingService.GetViewAsync(Arg.Any<CancellationToken>())
            .Returns(new SharingView { IncludesShared = true });

        // Act
        IRenderedComponent<HouseholdViewSwitch> cut = Render();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Including household");
            await Assert.That(cut.Markup).Contains("Just me");
        }
    }

    [Test]
    public async Task ChoosingJustMe_SavesItAndRefreshesThePage()
    {
        // Arrange
        _sharingService.GetViewAsync(Arg.Any<CancellationToken>())
            .Returns(new SharingView { IncludesShared = true });
        _sharingService.ChangeViewAsync(Arg.Any<ChangeSharingView>(), Arg.Any<CancellationToken>())
            .Returns(new SharingView { IncludesShared = false });
        int refreshed = 0;
        _applicationState.Synced += () =>
        {
            refreshed++;
            return Task.CompletedTask;
        };
        IRenderedComponent<HouseholdViewSwitch> cut = Render();

        // Act
        await cut.InvokeAsync(() => cut.Instance.ChangeAsync(false));

        // Assert
        using (Assert.Multiple())
        {
            await _sharingService.Received(1).ChangeViewAsync(Arg.Is<ChangeSharingView>(x => !x.IncludeShared),
                Arg.Any<CancellationToken>());
            await Assert.That(refreshed).IsEqualTo(1);
        }
    }

    private IRenderedComponent<HouseholdViewSwitch> Render() =>
        Render<HouseholdViewSwitch>(p => p.AddCascadingValue(_applicationState));
}
