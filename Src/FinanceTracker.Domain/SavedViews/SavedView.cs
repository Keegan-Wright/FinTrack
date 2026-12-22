using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.SavedViews;

/// <summary>
/// The transactions page's filters saved under a name, e.g. "Joint bills, last 3 months". It keeps the filter link
/// the page opens with, so opening the view is opening the link. Shared views run over what the viewer can see.
/// </summary>
public sealed class SavedView : AggregateRoot
{
    /// <summary>
    /// The longest a name can be.
    /// </summary>
    public const int MaxNameLength = 60;

    /// <summary>
    /// The longest a filter link can be.
    /// </summary>
    public const int MaxLinkLength = 2000;

    [Obsolete("EF Use Only")]
    private SavedView()
    {
        Name = string.Empty;
        Link = string.Empty;
    }

    /// <param name="userId">Whose it is.</param>
    /// <param name="name">What it's called.</param>
    /// <param name="link">The filter link, e.g. <c>#period=last-3-months&amp;tag=Bills</c>, empty for none.</param>
    public SavedView(Guid userId, string name, string link) : base(userId)
    {
        Name = string.Empty;
        Link = string.Empty;
        Rename(name);
        ChangeLink(link);
    }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// The filter link the transactions page opens with, everything after the address's #, with the #. Empty for no
    /// filters.
    /// </summary>
    public string Link { get; private set; }

    /// <summary>
    /// The user renames it.
    /// </summary>
    /// <param name="name">Its new name.</param>
    /// <exception cref="ArgumentException">It's blank or too long.</exception>
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (name.Length > MaxNameLength)
        {
            throw new ArgumentException($"Keep the name to {MaxNameLength} characters.", nameof(name));
        }

        Name = name;
    }

    /// <summary>
    /// The user saves other filters over it.
    /// </summary>
    /// <param name="link">The new filter link, empty for none.</param>
    /// <exception cref="ArgumentException">It isn't a filter link, or it's too long.</exception>
    public void ChangeLink(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (link.Length > MaxLinkLength)
        {
            throw new ArgumentException($"Keep the filters to {MaxLinkLength} characters.", nameof(link));
        }

        if (link.Length > 0 && link[0] != '#')
        {
            throw new ArgumentException("A filter link starts with #.", nameof(link));
        }

        Link = link;
    }
}
