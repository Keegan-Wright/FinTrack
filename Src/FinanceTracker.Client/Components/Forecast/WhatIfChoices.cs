using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// What a what if change can be for, the bills, goals and debts to pick from and whether there's pay to change.
/// </summary>
/// <param name="Bills">The bills, standing orders and direct debits still to go out in the forecast, by name.</param>
/// <param name="Goals">The user's savings goals, by name.</param>
/// <param name="Debts">The user's debts still owed, by name.</param>
/// <param name="HasPay">Whether the forecast has pay coming in.</param>
/// <param name="Today">The forecast's first day.</param>
/// <param name="Until">The forecast's last day.</param>
public sealed record WhatIfChoices(
    IReadOnlyList<WhatIfChoice> Bills,
    IReadOnlyList<WhatIfChoice> Goals,
    IReadOnlyList<WhatIfChoice> Debts,
    bool HasPay,
    DateOnly Today,
    DateOnly Until)
{
    /// <summary>
    /// The bills still to go out in <paramref name="forecast"/>, whether it has pay, and the goals and debts given.
    /// </summary>
    /// <param name="forecast">The forecast as it is.</param>
    /// <param name="goals">The user's savings goals.</param>
    /// <param name="debts">The user's debts still owed.</param>
    public static WhatIfChoices From(CashFlowForecast forecast, IEnumerable<WhatIfChoice> goals,
        IEnumerable<WhatIfChoice> debts)
    {
        ArgumentNullException.ThrowIfNull(forecast);

        List<ForecastDayItem> items = [.. forecast.Days.SelectMany(static x => x.Items)];

        List<WhatIfChoice> bills = [.. items
            .Where(static x => x.SourceId is not null)
            .DistinctBy(static x => x.SourceId)
            .Select(static x => new WhatIfChoice(x.SourceId!.Value, x.Name))
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)];

        DateOnly today = forecast.Days.Count > 0 ? forecast.Days[0].Date : DateOnly.MinValue;
        DateOnly until = forecast.Days.Count > 0 ? forecast.Days[^1].Date : DateOnly.MinValue;

        return new WhatIfChoices(bills, [.. goals], [.. debts],
            items.Exists(static x => x.Kind == ForecastItemKind.Pay), today, until);
    }
}
