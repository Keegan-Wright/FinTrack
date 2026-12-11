namespace FinanceTracker.Client.Components.Search;

/// <summary>
/// One of the app's pages as search finds it, see <see cref="AppPages"/>.
/// </summary>
/// <param name="Title">What it's called, as in the menu.</param>
/// <param name="Href">Its address, without the leading slash, empty for the dashboard.</param>
/// <param name="Icon">Its icon, as in the menu.</param>
/// <param name="Section">The menu section it's in, e.g. <c>Money</c>.</param>
/// <param name="Keywords">Other words it's found by, e.g. <c>tags</c> for Tags or <c>export</c> for Your data.</param>
/// <param name="AdminOnly">Whether only admins see it.</param>
public sealed record AppPage(
    string Title,
    string Href,
    string Icon,
    string Section,
    IReadOnlyList<string> Keywords,
    bool AdminOnly = false);
