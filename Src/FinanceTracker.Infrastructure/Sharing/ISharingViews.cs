using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// Whether the user's money pages include what's shared with them, Including household or Just me, see
/// <see cref="SharingService"/>.
/// </summary>
public interface ISharingViews
{
    /// <inheritdoc cref="ISharingService.GetViewAsync"/>
    Task<SharingView> GetViewAsync(CancellationToken cancellationToken);

    /// <inheritdoc cref="ISharingService.ChangeViewAsync"/>
    Task<SharingView> ChangeViewAsync(ChangeSharingView request, CancellationToken cancellationToken);
}
