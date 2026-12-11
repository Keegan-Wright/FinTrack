namespace FinanceTracker.Client.Components.Search;

/// <summary>
/// A page or a named thing search found, see <see cref="SearchMatcher"/>.
/// </summary>
/// <param name="Title">What it's called.</param>
/// <param name="Kind">What it is, e.g. <c>Page</c> or <c>Budget</c>.</param>
/// <param name="Icon">Its icon.</param>
/// <param name="Href">Where it opens, without the leading slash.</param>
public sealed record SearchResult(string Title, string Kind, string Icon, string Href);
