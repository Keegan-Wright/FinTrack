namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// A number per user that moves on whenever anything the user owns is saved, and one for everyone that moves when a
/// change can't be traced to a user. Cached results are keyed on them, so a change leaves old entries unreachable.
/// </summary>
public interface IUserDataVersions
{
    /// <summary>
    /// A stamp of the current versions of <paramref name="owners"/> and everyone's, for a cache key. It changes
    /// whenever any of their data is saved.
    /// </summary>
    /// <param name="owners">Whose data the result is worked out from, in any order.</param>
    string StampFor(IEnumerable<Guid> owners);

    /// <summary>
    /// Moves <paramref name="userId"/>'s version on, after their data was saved.
    /// </summary>
    /// <param name="userId">The user.</param>
    void Changed(Guid userId);

    /// <summary>
    /// Moves everyone's version on, after a change that couldn't be traced to a user.
    /// </summary>
    void ChangedForEveryone();
}
