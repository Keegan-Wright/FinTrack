namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// How much a forecast's accounts grow each month.
/// </summary>
public static class ForecastSurplus
{
    /// <summary>
    /// The average days in a month, a year's over twelve.
    /// </summary>
    private const decimal DaysInAMonth = 365.25m / 12;

    /// <summary>
    /// What every account together gains, or loses, a month on average from today to the forecast's last day. Money
    /// moved between the accounts followed doesn't change it, money leaving them does.
    /// </summary>
    /// <param name="inputs">What the forecast worked from, for today's balances.</param>
    /// <param name="forecast">The forecast.</param>
    public static decimal PerMonth(ForecastInputs inputs, CashFlowForecast forecast)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(forecast);

        if (forecast.Days.Count == 0)
        {
            return 0;
        }

        decimal start = inputs.Accounts.Sum(static x => x.Balance);
        decimal end = forecast.Days[^1].Balance;
        decimal months = forecast.Days.Count / DaysInAMonth;

        return Math.Round((end - start) / months, 2);
    }
}
