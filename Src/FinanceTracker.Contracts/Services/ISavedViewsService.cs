using FinanceTracker.Contracts.SavedViews;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The user's saved views of the transactions page, those shared with them, and which are pinned to the dashboard.
/// </summary>
public interface ISavedViewsService
{
    /// <summary>
    /// The user's views and those shared with them, by name.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<SavedView>> GetSavedViewsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a view. Validate the request with <see cref="Validation.SaveSavedViewValidator"/> first.
    /// </summary>
    /// <param name="view">Its name and filters.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The view as stored, with its new id.</returns>
    /// <exception cref="NameTakenException">The user already has a view with that name.</exception>
    Task<SavedView> AddSavedViewAsync(SaveSavedView view, CancellationToken cancellationToken);

    /// <summary>
    /// Renames a view or saves other filters over it, the user's own or one shared with changes allowed. Validate
    /// the request with <see cref="Validation.SaveSavedViewValidator"/> first.
    /// </summary>
    /// <param name="id">The view.</param>
    /// <param name="view">Its name and filters.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">There's no view <paramref name="id"/> the user can change.</exception>
    /// <exception cref="NameTakenException">Its owner already has another view with that name.</exception>
    Task<SavedView> UpdateSavedViewAsync(Guid id, SaveSavedView view, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes one of the user's own views, and everyone's pins of it.
    /// </summary>
    /// <param name="id">The view.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether it was found.</returns>
    Task<bool> DeleteSavedViewAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Pins a view the user can see to their dashboard, or unpins it.
    /// </summary>
    /// <param name="id">The view.</param>
    /// <param name="pinned">Whether it's pinned.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">There's no view <paramref name="id"/> the user can see.</exception>
    Task<SavedView> PinSavedViewAsync(Guid id, bool pinned, CancellationToken cancellationToken);
}
