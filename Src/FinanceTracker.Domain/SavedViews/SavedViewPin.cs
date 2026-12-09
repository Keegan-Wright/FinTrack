using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.SavedViews;

/// <summary>
/// A saved view the user pinned to their dashboard, their own or one shared with them, so each person pins their
/// own.
/// </summary>
public sealed class SavedViewPin : AggregateRoot
{
    [Obsolete("EF Use Only")]
    private SavedViewPin()
    {
    }

    /// <param name="userId">Who pinned it.</param>
    /// <param name="savedViewId">The view.</param>
    public SavedViewPin(Guid userId, Guid savedViewId) : base(userId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(savedViewId, Guid.Empty);
        SavedViewId = savedViewId;
    }

    /// <summary>
    /// The view.
    /// </summary>
    public Guid SavedViewId { get; private set; }
}
