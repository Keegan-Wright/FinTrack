using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Navigation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Unit.Client.Navigation;

public class PageLinksTests : BunitContext
{
    [Test]
    [Arguments("/Transactions#text=coffee", "http://localhost/Transactions#text=Coffee", true)]
    [Arguments("/Transactions", "http://localhost/Transactions#text=Coffee", true)]
    [Arguments("/Budgets", "http://localhost/Transactions#text=Coffee", false)]
    [Arguments("/Transactions?view=1", "http://localhost/Transactions?view=2#tag=Bills", true)]
    [Arguments("/Budgets", "http://localhost/Transactions?view=2#tag=Bills", false)]
    public async Task Follow_RaisesFollowedOnPage_ForLinksToThePageThatsOpen(string open, string link, bool raised)
    {
        // Arrange
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(open);
        PageLinks links = new(navigation);
        string? followed = null;
        links.FollowedOnPage += address => followed = address;

        // Act
        links.Follow(link);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(followed is not null).IsEqualTo(raised);
            await Assert.That(navigation.Uri).IsEqualTo(link);
        }
    }
}
