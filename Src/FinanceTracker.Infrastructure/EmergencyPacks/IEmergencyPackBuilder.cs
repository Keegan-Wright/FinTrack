namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// Gathers what goes in the current user's pack.
/// </summary>
public interface IEmergencyPackBuilder
{
    /// <summary>
    /// Everything in the pack, the user's own and what's joint or shared with them, as of
    /// <paramref name="today"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmergencyPackContent> BuildAsync(DateOnly today, CancellationToken cancellationToken);
}
