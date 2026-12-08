using FinanceTracker.Contracts.Health;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The dashboard's health figures. Savings rate, runway, fixed against flexible and debt to income.
/// </summary>
public interface IHealthService
{
    /// <summary>
    /// Each figure for the last 12 finished months, today's runway, and pointers for any past a fixed line. Worked
    /// out each time over the accounts in view, nothing is stored.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<HealthFigures> GetHealthAsync(CancellationToken cancellationToken);
}
