using FinanceTracker.Contracts.Forecasting;
using DomainForecast = FinanceTracker.Domain.Forecasting.CashFlowForecast;
using DomainForecastAccount = FinanceTracker.Domain.Forecasting.ForecastAccount;
using DomainForecastDay = FinanceTracker.Domain.Forecasting.ForecastDay;
using DomainForecastItem = FinanceTracker.Domain.Forecasting.ForecastItem;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <summary>
/// A forecast as the API sends it.
/// </summary>
internal static class ForecastMapper
{
    /// <summary>
    /// <paramref name="forecast"/> as the API sends it.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="accounts">The accounts it follows.</param>
    /// <param name="keepAtLeast">What the user wants to keep at least.</param>
    public static CashFlowForecast ToContract(DomainForecast forecast, IEnumerable<DomainForecastAccount> accounts,
        decimal keepAtLeast)
    {
        ArgumentNullException.ThrowIfNull(forecast);
        ArgumentNullException.ThrowIfNull(accounts);

        return new CashFlowForecast
        {
            Accounts = [.. accounts.Select(static x =>
                new ForecastAccount { AccountId = x.Id, Name = x.Name, IsSavings = x.IsSavings })],
            Days = [.. forecast.Days.Select(ToContract)],
            NextPayday = forecast.NextPayday,
            SpendUntil = forecast.SpendUntil,
            LowestBalance = forecast.LowestBalance,
            LowestOn = forecast.LowestOn,
            LowestSpendableBalance = forecast.LowestSpendableBalance,
            LowestSpendableOn = forecast.LowestSpendableOn,
            SafeToSpendPerDay = forecast.SafeToSpendPerDay,
            FirstBelowZeroOn = forecast.FirstBelowZeroOn,
            KeepAtLeast = keepAtLeast,
            GoesBelowZero = forecast.GoesBelowZero
        };
    }

    /// <summary>
    /// A day as the API sends it.
    /// </summary>
    /// <param name="day">The day.</param>
    private static ForecastDay ToContract(DomainForecastDay day) => new()
    {
        Date = day.On,
        Balance = day.Balance,
        SpendableBalance = day.SpendableBalance,
        Accounts = [.. day.AccountBalances.Select(static x =>
            new ForecastAccountBalance { AccountId = x.Key, Balance = x.Value })],
        Items = [.. day.Items.Select(ToContract)]
    };

    /// <summary>
    /// An item as the API sends it.
    /// </summary>
    /// <param name="item">The item.</param>
    private static ForecastDayItem ToContract(DomainForecastItem item) => new()
    {
        Name = item.Name,
        Amount = item.Amount,
        Kind = (ForecastItemKind)item.Kind,
        AccountId = item.AccountId,
        MovedToAccountId = item.MovedTo,
        SourceId = item.SourceId
    };
}
