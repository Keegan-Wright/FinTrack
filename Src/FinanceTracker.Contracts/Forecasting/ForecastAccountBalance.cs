using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// One account's forecast balance at the end of a day.
/// </summary>
public class ForecastAccountBalance
{
    /// <summary>
    /// The account's id.
    /// </summary>
    [Description("The account's id")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// Its balance at the end of the day. For a card, what's owed as a negative amount.
    /// </summary>
    [Description("The account's balance at the end of the day")]
    public decimal Balance { get; init; }
}
