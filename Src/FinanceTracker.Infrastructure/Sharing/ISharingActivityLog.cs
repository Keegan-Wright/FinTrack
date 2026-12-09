using FinanceTracker.Contracts.Sharing;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// What the people the user shares with changed of the user's, see <see cref="Domain.Sharing.SharingActivity"/>.
/// </summary>
public interface ISharingActivityLog
{
    /// <inheritdoc cref="Contracts.Services.ISharingService.GetActivityAsync"/>
    IAsyncEnumerable<SharingActivityLine> GetActivityAsync(CancellationToken cancellationToken);
}
