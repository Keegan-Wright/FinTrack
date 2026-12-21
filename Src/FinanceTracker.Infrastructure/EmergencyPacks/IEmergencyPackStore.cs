using FinanceTracker.Contracts.EmergencyPacks;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// Keeps what the current user adds to their "if something happens to me" pack.
/// </summary>
public interface IEmergencyPackStore
{
    /// <summary>
    /// The user's pack, empty until they add something.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmergencyPack> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves the people to contact and the free text, replacing what was there.
    /// </summary>
    /// <param name="pack">What to keep.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmergencyPack> SaveAsync(SaveEmergencyPack pack, CancellationToken cancellationToken);

    /// <summary>
    /// Notes the user made their pack on <paramref name="day"/>, so the reminder waits until 6 months after.
    /// </summary>
    /// <param name="day">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task MadeAsync(DateOnly day, CancellationToken cancellationToken);
}
