namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// Pauses or resumes a bank connection's syncs.
/// </summary>
public sealed record ChangeConnectionSync
{
    /// <summary>
    /// Whether its syncs are paused, keeping what's already synced.
    /// </summary>
    public required bool Paused { get; init; }
}
