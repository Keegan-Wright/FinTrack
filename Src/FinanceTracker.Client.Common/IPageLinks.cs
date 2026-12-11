namespace FinanceTracker.Client.Common;

/// <summary>
/// Follows links within the app. Blazor doesn't start the page that's open again for a link to itself, e.g.
/// search's "See all" from Transactions, and doesn't tell it at all when only the part after the # changes. This
/// tells it.
/// </summary>
public interface IPageLinks
{
    /// <summary>
    /// A link followed to the page that's open. Given the full address.
    /// </summary>
    event Action<string>? FollowedOnPage;

    /// <summary>
    /// Goes to <paramref name="href"/>, telling the page that's open when it's a link to itself.
    /// </summary>
    /// <param name="href">Where to go, relative to the app or in full.</param>
    void Follow(string href);
}
