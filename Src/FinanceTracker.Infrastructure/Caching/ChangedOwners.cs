namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// Whose data a save changed, for <see cref="UserDataVersionInterceptor"/>.
/// </summary>
internal sealed class ChangedOwners
{
    /// <summary>
    /// The users whose rows changed.
    /// </summary>
    public HashSet<Guid> UserIds { get; } = [];

    /// <summary>
    /// Whether a changed row couldn't be traced to a user, so everyone's results are dropped.
    /// </summary>
    public bool Everyone { get; set; }
}
