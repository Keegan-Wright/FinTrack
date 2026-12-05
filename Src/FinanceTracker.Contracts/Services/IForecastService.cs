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

    /// <summary>
    /// Changes what the user wants to keep at least, giving the forecast with it taken off safe to spend.
    /// </summary>
    /// <param name="change">The amount.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<CashFlowForecast> ChangeKeepAtLeastAsync(ChangeKeepAtLeast change, CancellationToken cancellationToken);

    /// <summary>
    /// The forecast with <paramref name="whatIf"/>'s changes tried on a copy of what it works from, compared with it
    /// as it is, and when each savings goal and debt finishes before and after. Nothing real changes.
    /// </summary>
    /// <param name="whatIf">The changes to try.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<WhatIfResult> WhatIfAsync(TryWhatIf whatIf, CancellationToken cancellationToken);
}
