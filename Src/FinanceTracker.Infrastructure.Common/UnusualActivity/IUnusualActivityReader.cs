namespace FinanceTracker.Infrastructure.Common.UnusualActivity;

/// <summary>
/// Finds payments worth a second look over any days, for the accounts the user sees. The same checks as the unusual
/// activity notifications, whatever the user's notification settings.
/// </summary>
public interface IUnusualActivityReader
{
    /// <summary>
    /// The payments worth a second look paid from <paramref name="from"/> to <paramref name="to"/>, newest first.
    /// </summary>
    /// <param name="from">The first day, where the user is.</param>
    /// <param name="to">The last day, where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<UnusualPayment>> GetUnusualAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
