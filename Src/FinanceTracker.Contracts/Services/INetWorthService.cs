using FinanceTracker.Contracts.NetWorth;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's net worth and account balances over time, from the snapshots each sync takes and the history
/// worked out before them.
/// </summary>
public interface INetWorthService
{
    /// <summary>
    /// Net worth from <paramref name="from"/> on, how it's changed this month and year, and what makes it up today.
    /// </summary>
    /// <param name="from">The first day, null for all of it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<NetWorthHistory> GetNetWorthAsync(DateOnly? from, CancellationToken cancellationToken);

    /// <summary>
    /// Each of the user's accounts' closing balances from <paramref name="from"/> on.
    /// </summary>
    /// <param name="from">The first day, null for all of it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<AccountBalanceHistory> GetBalanceHistoriesAsync(DateOnly? from,
        CancellationToken cancellationToken);

    /// <summary>
    /// The user's net worth carried forward to their target age in today's money, with a what if tried on it.
    /// </summary>
    /// <param name="whatIf">A change to try without saving, <see cref="ProjectionWhatIf.None"/> for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<NetWorthProjection> GetProjectionAsync(ProjectionWhatIf whatIf, CancellationToken cancellationToken);

    /// <summary>
    /// Saves what the user's projection assumes, and gives it as it now is.
    /// </summary>
    /// <param name="settings">What it assumes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<NetWorthProjection> SaveProjectionSettingsAsync(ProjectionSettings settings,
        CancellationToken cancellationToken);
}
