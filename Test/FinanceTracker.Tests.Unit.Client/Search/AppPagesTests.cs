using Bunit;
using Bunit.TestDoubles;
using FinanceTracker.Client.Components.Search;
using FinanceTracker.Client.Layout;
using FinanceTracker.Contracts.Auth;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Tests.Unit.Client.Search;

/// <summary>
/// Search finds every page the menu links to, so a page added to the menu is added to search too.
/// </summary>
public class AppPagesTests : ComponentTestBase
{
    [Test]
    public async Task All_HasEveryPageInTheMenu()
    {
        // Arrange, as an admin with something to review, so every link shows
        BunitAuthorizationContext authorization = AddAuthorization();
        authorization.SetAuthorized("someone");
        authorization.SetRoles(FinTrackRoles.Admin);
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        // Act
        IRenderedComponent<NavMenu> menu = Render<NavMenu>(p => p
            .Add(x => x.TransfersToReview, 1)
            .Add(x => x.SubscriptionsToReview, 1));

        // Assert
        List<string> linked = menu.FindAll("a.mud-nav-link")
            .Select(static x => x.GetAttribute("href") ?? string.Empty)
            .ToList();

        HashSet<string> searched = AppPages.All.Select(static x => x.Href).ToHashSet(StringComparer.Ordinal);
        await Assert.That(linked.Where(x => !searched.Contains(x))).IsEmpty();
    }

    [Test]
    public async Task All_EachPageOnce() =>
        await Assert.That(AppPages.All.Select(static x => x.Href).Distinct().Count()).IsEqualTo(AppPages.All.Count);
}
