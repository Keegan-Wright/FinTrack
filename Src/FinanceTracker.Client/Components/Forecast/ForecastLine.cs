using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// Money in or out on a day of the Forecast page's list.
/// </summary>
/// <param name="Name">What it is, e.g. <c>Rent</c>.</param>
/// <param name="Amount">The amount, negative for money out of the view.</param>
/// <param name="Kind">Where it comes from.</param>
/// <param name="From">The account it's in, null when only that account is viewed.</param>
/// <param name="To">The account it's moved to, null when it isn't a move or that's the account viewed.</param>
public sealed record ForecastLine(string Name, decimal Amount, ForecastItemKind Kind, string? From, string? To);
