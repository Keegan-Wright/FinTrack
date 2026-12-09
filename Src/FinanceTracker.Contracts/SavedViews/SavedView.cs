using System.ComponentModel;

namespace FinanceTracker.Contracts.SavedViews;

/// <summary>
/// The transactions page's filters saved under a name, the user's own or one shared with them.
/// </summary>
public class SavedView
{
    /// <summary>
    /// Its id.
    /// </summary>
    [Description("Id of the saved view")]
    public Guid Id { get; init; }

    /// <summary>
    /// What it's called, e.g. "Joint bills, last 3 months".
    /// </summary>
    [Description("Name of the saved view")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// The filter link the transactions page opens with, see <see cref="Transactions.TransactionFilterLink"/>.
    /// </summary>
    [Description("The filters, as the transactions page's address has them after the #")]
    public string Link { get; init; } = string.Empty;

    /// <summary>
    /// The first and last name of whoever shares it with the user, null when it's their own.
    /// </summary>
    [Description("Who shares the view with the user, empty when it's their own")]
    public string? SharedBy { get; init; }

    /// <summary>
    /// Whether the user can rename it or save other filters over it. That's their own, or one shared with changes
    /// allowed. Only its owner deletes it.
    /// </summary>
    [Description("Whether the user can edit the view")]
    public bool CanChange { get; init; } = true;

    /// <summary>
    /// Whether the user pinned it to their dashboard.
    /// </summary>
    [Description("Whether the view is pinned to the user's dashboard")]
    public bool IsPinned { get; init; }
}
