using FinanceTracker.Contracts.Classifications;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's custom classifications (tags), and applying them to transactions.
/// </summary>
/// <remarks>
/// Methods that look up by id throw <see cref="InvalidOperationException"/> when the id doesn't exist or belongs to
/// another user, so one user can't read or change another's classifications.
/// </remarks>
public interface IClassificationService
{
    /// <summary>
    /// All of the user's custom classifications, in no particular order.
    /// </summary>
    IAsyncEnumerable<Classification> GetAllCustomClassificationsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One of the user's custom classifications.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no classification with <paramref name="id"/>.</exception>
    Task<GetClassification> GetClassificationAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a custom classification for the user. Validate the request with
    /// <see cref="Validation.AddClassificationsRequestValidator"/> first.
    /// </summary>
    /// <returns>The classification as stored, with its new id.</returns>
    /// <exception cref="NameTakenException">The user already has a tag called that, in any case.</exception>
    Task<Classification> AddCustomClassificationAsync(AddClassifications classification,
        CancellationToken cancellationToken);

    /// <summary>
    /// Renames one of the user's custom classifications, wherever it's used.
    /// </summary>
    /// <returns>The classification as stored.</returns>
    /// <exception cref="NotFoundException">The user has no classification with <paramref name="id"/>.</exception>
    /// <exception cref="NameTakenException">The user already has another tag called that, in any case.</exception>
    Task<Classification> RenameCustomClassificationAsync(Guid id, RenameClassification request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Puts one of the user's custom classifications in a group, or in none, for the needs, wants and savings view.
    /// The same classifications as <see cref="RenameCustomClassificationAsync"/> can be changed.
    /// </summary>
    /// <returns>The classification as stored.</returns>
    /// <exception cref="NotFoundException">The user has no classification with <paramref name="id"/> they can
    /// change.</exception>
    Task<Classification> ChangeTagGroupAsync(Guid id, ChangeTagGroup request, CancellationToken cancellationToken);

    /// <summary>
    /// The share of money in the user aims to put towards needs, wants and savings, 50/30/20 until they change it.
    /// </summary>
    Task<TagGroupSplit> GetTagGroupSplitAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Changes the share of money in the user aims to put towards needs, wants and savings. Validate the request
    /// with <see cref="Validation.TagGroupSplitValidator"/> first.
    /// </summary>
    /// <returns>The split as stored.</returns>
    Task<TagGroupSplit> ChangeTagGroupSplitAsync(TagGroupSplit request, CancellationToken cancellationToken);

    /// <summary>
    /// Applies classifications to one of the user's transactions. Classifications the user doesn't own are
    /// skipped, ones already applied are left as they are. Validate the request with
    /// <see cref="Validation.AddCustomClassificationsToTransactionRequestValidator"/> first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The user has no transaction with the request's id.</exception>
    Task AddCustomClassificationsToTransactionAsync(AddCustomClassificationsToTransaction model,
        CancellationToken cancellationToken);

    /// <summary>
    /// Deletes one of the user's custom classifications and removes it from every transaction it was applied to, and
    /// from every rule that adds it and every budget and savings goal that covers it. A rule left with nothing to do is
    /// disabled, a budget or goal left with no tags covers nothing until it's given one.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no classification with <paramref name="id"/>.</exception>
    Task RemoveCustomClassificationAsync(Guid id, CancellationToken cancellationToken);
}
