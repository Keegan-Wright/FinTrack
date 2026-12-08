using FinanceTracker.Contracts.Places;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The names the signed in user gives places, worked out from the bank's descriptions. The Places report is on
/// <see cref="IReportService.GetPlacesAsync"/>.
/// </summary>
public interface IPlacesService
{
    /// <summary>
    /// Every place the user's transactions were at, as they name them, in order, for a rule's place.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<KnownPlaces> GetKnownPlacesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Every place the user renamed, for their backup.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<RenamedPlace> GetRenamedPlacesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Renames a place. Giving it another place's name merges the two. Rules that look at the place run again over
    /// the user's transactions, so tags follow the new name.
    /// </summary>
    /// <param name="request">The place and its new name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RenamePlaceAsync(RenamePlace request, CancellationToken cancellationToken);

    /// <summary>
    /// Goes back to the bank's name for a place, undoing a rename or taking it out of a merge. Rules that look at the
    /// place run again too.
    /// </summary>
    /// <param name="request">The place, by the bank's name for it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ResetPlaceAsync(ResetPlace request, CancellationToken cancellationToken);
}
