using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Ai.Tools.Forecast;

/// <summary>
/// Money expected in or out on a forecast day.
/// </summary>
/// <param name="Name">What it is, e.g. a bill's name or the payer of the user's pay.</param>
/// <param name="Kind">Where it comes from. Pay, Bill, StandingOrder, DirectDebit or PaydaySplit.</param>
/// <param name="Amount">Money in as a positive amount, money out as a negative one.</param>
/// <param name="Account">The account it's in or out of.</param>
public sealed record ForecastMoneyFound(string Name, ForecastItemKind Kind, decimal Amount, string Account)
{
    /// <summary>
    /// The user's own account the money goes into, e.g. a card being paid off. Null when it leaves their accounts.
    /// </summary>
    public string? MovedTo { get; init; }
}
