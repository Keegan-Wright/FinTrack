using FinanceTracker.Client.Common;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.Navigation;

/// <summary>
/// Follows links through <see cref="NavigationManager"/>, raising <see cref="FollowedOnPage"/> for those to the
/// page that's open.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IPageLinks>]
public sealed class PageLinks(NavigationManager navigationManager) : IPageLinks
{
    /// <inheritdoc/>
    public event Action<string>? FollowedOnPage;

    /// <inheritdoc/>
    public void Follow(string href)
    {
        Uri from = new(navigationManager.Uri);
        Uri to = navigationManager.ToAbsoluteUri(href);
        navigationManager.NavigateTo(href);

        if (SamePage(from, to))
        {
            FollowedOnPage?.Invoke(to.AbsoluteUri);
        }
    }

    /// <summary>
    /// Whether going from <paramref name="from"/> to <paramref name="to"/> stays on the same page. Where only the
    /// part after the # changes Blazor doesn't raise <see cref="NavigationManager.LocationChanged"/>. Otherwise it
    /// gives the page that's open its new query parameters without starting it again.
    /// </summary>
    private static bool SamePage(Uri from, Uri to) =>
        string.Equals(from.GetLeftPart(UriPartial.Path), to.GetLeftPart(UriPartial.Path),
            StringComparison.OrdinalIgnoreCase);
}
