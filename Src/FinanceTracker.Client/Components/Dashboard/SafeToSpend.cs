using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// What the dashboard shows of the cash flow forecast, without its days, so the page carries little from the
/// prerender to the browser.
/// </summary>
/// <param name="PerDay">What can be spent each day until <paramref name="Until"/> on top of what's forecast.</param>
/// <param name="Until">The last day it covers.</param>
/// <param name="NextPayday">The next payday, null when there's no pay to go by.</param>
/// <param name="LowestBalance">The lowest balance of every account but savings together before then, what
/// <paramref name="PerDay"/> goes by.</param>
/// <param name="LowestOn">The first day it's that low.</param>
/// <param name="GoesBelowZero">Whether it goes below nothing before then.</param>
/// <param name="HasAccounts">Whether there are any accounts to forecast.</param>
public sealed record SafeToSpend(
    decimal PerDay,
    DateOnly Until,
    DateOnly? NextPayday,
    decimal LowestBalance,
    DateOnly LowestOn,
    bool GoesBelowZero,
    bool HasAccounts)
{
    /// <summary>
    /// What the dashboard shows of <paramref name="forecast"/>.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    public static SafeToSpend From(CashFlowForecast forecast)
    {
        ArgumentNullException.ThrowIfNull(forecast);

        return new SafeToSpend(forecast.SafeToSpendPerDay, forecast.SpendUntil, forecast.NextPayday,
            forecast.LowestSpendableBalance, forecast.LowestSpendableOn, forecast.GoesBelowZero,
                forecast.Accounts.Count > 0);
    }
}
