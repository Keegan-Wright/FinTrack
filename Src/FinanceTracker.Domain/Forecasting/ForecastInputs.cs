namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// Everything <see cref="CashFlowForecaster"/> works from.
/// </summary>
/// <param name="Today">The first day forecast, where the user is.</param>
/// <param name="Until">The last day forecast, included.</param>
/// <param name="NextPayday">The next payday after today, null when there's no pay to go by.</param>
/// <param name="Accounts">The accounts followed, with their balances today.</param>
/// <param name="Items">Money expected in or out on set days.</param>
/// <param name="Spreads">Money out spread over runs of days.</param>
/// <param name="Buffer">What the user wants to keep at least, taken off before safe to spend.</param>
public sealed record ForecastInputs(
    DateOnly Today,
    DateOnly Until,
    DateOnly? NextPayday,
    IReadOnlyList<ForecastAccount> Accounts,
    IReadOnlyList<ForecastItem> Items,
    IReadOnlyList<ForecastSpread> Spreads,
    decimal Buffer = 0);
