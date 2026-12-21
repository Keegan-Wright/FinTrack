using System.ComponentModel;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Forecast;

/// <summary>
/// Tools for the user's cash flow forecast.
/// </summary>
/// <param name="forecastService">Reads the forecast, the same as the dashboard.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class ForecastTools(IForecastService forecastService, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with every forecast, saying how to read it.
    /// </summary>
    private const string HowToRead =
        "Safe to spend is the lowest balance before the next payday, savings accounts left out, shared over the " +
        "days left. It's what's spare each day on top of everything forecast. The lowest balance leaves savings " +
        "out too. Each day's balance counts every account, savings included and cards as what's owed, and its " +
        "spendable balance leaves savings out. They start from today's balances less money pending out. " +
        "Pay comes from the user's pay schedule, bills on their due days, and what's left of each budget is spread " +
        "evenly over the rest of its month, or over a one-off budget's own days. " +
        "Savings goals and debts are only counted through the payday allocation. A bill paying another of the " +
        "user's accounts, such as a card, moves money between them. " +
        ToolText.FromPeople;

    /// <summary>
    /// Goes with a forecast without pay to go by.
    /// </summary>
    private const string NoPay =
        " FinTrack hasn't picked up the user's pay, so no pay is forecast and safe to spend runs to the end of the " +
        "month. Say that.";

    /// <summary>
    /// Goes with a forecast without any accounts.
    /// </summary>
    private const string NoAccounts =
        "The user has no accounts connected, so there's nothing to forecast. Say that, rather than that they have " +
        "nothing.";

    /// <summary>
    /// The user's forecast up to <paramref name="until"/>.
    /// </summary>
    /// <param name="until">The last day of days to give.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_cash_flow_forecast")]
    [Description("Forecasts the user's balances from today: what's safe to spend each day until payday, the lowest " +
        "point before then and whether it goes below zero, and each day ahead with money coming in or going out. " +
        "Answers questions like am I OK until payday.")]
    public async Task<ForecastSummary> GetCashFlowForecastAsync(
        [Description("The last day of days to give, as yyyy-MM-dd, up to three months ahead. Leave out for up to " +
            "the next payday.")] DateOnly? until = null,
        CancellationToken cancellationToken = default)
    {
        CashFlowForecast forecast = await forecastService.GetForecastAsync(cancellationToken);
        string link = pageLinks.For(ToolLinks.Forecast);

        if (forecast.Accounts.Count == 0 || forecast.Days.Count == 0)
        {
            return new ForecastSummary(0, forecast.SpendUntil, 0, forecast.LowestOn, false, [], NoAccounts, link);
        }

        Dictionary<Guid, string> names = forecast.Accounts.ToDictionary(static x => x.AccountId, static x => x.Name);
        DateOnly last = LastDay(forecast, until);

        List<ForecastDayFound> days = [.. forecast.Days
            .Where(x =>
                x.Date <= last && (x.Date == last || x.Items.Any(static i => i.Kind != ForecastItemKind.Budget)))
            .Take(ToolText.MostRows)
            .Select(x => ToFound(x, names))];

        string note = HowToRead;

        if (forecast.NextPayday is null)
        {
            note += NoPay;
        }

        return new ForecastSummary(forecast.SafeToSpendPerDay, forecast.SpendUntil,
            forecast.LowestSpendableBalance, forecast.LowestSpendableOn, forecast.GoesBelowZero, days, note, link)
        {
            NextPayday = forecast.NextPayday,
            ForecastEnds = forecast.Days[^1].Date
        };
    }

    /// <summary>
    /// The last day to give, what was asked for within the forecast, otherwise the last day safe to spend covers.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="until">The last day asked for, null for none.</param>
    private static DateOnly LastDay(CashFlowForecast forecast, DateOnly? until)
    {
        DateOnly first = forecast.Days[0].Date;
        DateOnly end = forecast.Days[^1].Date;
        DateOnly last = until ?? forecast.SpendUntil;

        if (last < first)
        {
            return first;
        }

        if (last > end)
        {
            return end;
        }

        return last;
    }

    /// <summary>
    /// What a model sees of a day.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="names">The accounts' names, by id.</param>
    private static ForecastDayFound ToFound(ForecastDay day, Dictionary<Guid, string> names)
    {
        List<ForecastMoneyFound> money = [.. day.Items
            .Where(static x => x.Kind != ForecastItemKind.Budget)
            .Select(x => ToFound(x, names))];

        decimal budgets = -day.Items.Where(static x => x.Kind == ForecastItemKind.Budget).Sum(static x => x.Amount);

        return new ForecastDayFound(day.Date, day.Balance, day.SpendableBalance, money)
        {
            BudgetSpending = budgets > 0 ? budgets : null
        };
    }

    /// <summary>
    /// What a model sees of money in or out.
    /// </summary>
    /// <param name="item">The money.</param>
    /// <param name="names">The accounts' names, by id.</param>
    private static ForecastMoneyFound ToFound(ForecastDayItem item, Dictionary<Guid, string> names)
    {
        string? movedTo = null;

        if (item.MovedToAccountId is { } movedToId)
        {
            movedTo = names.GetValueOrDefault(movedToId);
        }

        return new ForecastMoneyFound(item.Name, item.Kind, item.Amount, names.GetValueOrDefault(item.AccountId, ""))
        {
            MovedTo = movedTo
        };
    }
}
