namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// Money out spread evenly over a run of days, e.g. what's left of a budget over the rest of its month.
/// </summary>
/// <param name="Name">What it is, e.g. the budget's name.</param>
/// <param name="AccountId">The account it comes out of.</param>
/// <param name="From">The first day.</param>
/// <param name="To">The last day, included.</param>
/// <param name="Amount">How much goes out over the days, as a positive amount.</param>
/// <param name="Kind">Where it comes from.</param>
public sealed record ForecastSpread(
    string Name,
    Guid AccountId,
    DateOnly From,
    DateOnly To,
    decimal Amount,
    ForecastItemKind Kind);
