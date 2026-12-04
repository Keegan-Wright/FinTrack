using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's cash flow forecast, their balances day by day from today, from their pay, bills, budgets and
/// payday allocation.
/// </summary>
public interface IForecastService
{
    /// <summary>
    /// The forecast from today for the next three months, with what's safe to spend until payday.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<CashFlowForecast> GetForecastAsync(CancellationToken cancellationToken);
}
