namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// One day of a forecast, its balances at the end of the day.
/// </summary>
/// <param name="On">The day.</param>
/// <param name="Balance">Every account together.</param>
/// <param name="SpendableBalance">Every account but savings together, what safe to spend goes by.</param>
/// <param name="AccountBalances">Each account's balance, by account.</param>
/// <param name="Items">What comes in and goes out on the day.</param>
public sealed record ForecastDay(
    DateOnly On,
    decimal Balance,
    decimal SpendableBalance,
    IReadOnlyDictionary<Guid, decimal> AccountBalances,
    IReadOnlyList<ForecastItem> Items);
