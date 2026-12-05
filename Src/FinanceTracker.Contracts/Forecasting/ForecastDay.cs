using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// One day of the forecast, its balances at the end of the day.
/// </summary>
public class ForecastDay
{
    /// <summary>
    /// The day.
    /// </summary>
    [Description("The day")]
    public DateOnly Date { get; init; }

    /// <summary>
    /// Every account together.
    /// </summary>
    [Description("Every account's balance together at the end of the day")]
    public decimal Balance { get; init; }

    /// <summary>
    /// Every account but savings together, what safe to spend goes by.
    /// </summary>
    [Description("Every account but savings together at the end of the day")]
    public decimal SpendableBalance { get; init; }

    /// <summary>
    /// Each account's balance.
    /// </summary>
    [Description("Each account's balance at the end of the day")]
    public List<ForecastAccountBalance> Accounts { get; init; } = [];

    /// <summary>
    /// What comes in and goes out on the day.
    /// </summary>
    [Description("What comes in and goes out on the day")]
    public List<ForecastDayItem> Items { get; init; } = [];
}
