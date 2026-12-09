namespace FinanceTracker.Contracts.SavedViews;

/// <summary>
/// A new saved view, or a saved view's new name and filters. Validated by
/// <see cref="Validation.SaveSavedViewValidator"/>.
/// </summary>
public class SaveSavedView
{
    /// <summary>
    /// The longest a name can be.
    /// </summary>
    public const int MaxNameLength = 60;

    /// <summary>
    /// The longest a filter link can be.
    /// </summary>
    public const int MaxLinkLength = 2000;

    /// <summary>
    /// What it's called.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The filter link, see <see cref="Transactions.TransactionFilterLink.Write"/>. Empty for no filters.
    /// </summary>
    public string Link { get; set; } = string.Empty;
}
