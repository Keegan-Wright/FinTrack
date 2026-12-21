using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// Which accounts the Forecast page shows, every account but savings, every account, or one, and what each day comes
/// to for them.
/// </summary>
public static class ForecastViews
{
    /// <summary>
    /// Every account but savings, what safe to spend goes by.
    /// </summary>
    public const string Spending = "spending";

    /// <summary>
    /// Every account, savings included.
    /// </summary>
    public const string Everything = "everything";

    /// <summary>
    /// The view of one account.
    /// </summary>
    /// <param name="accountId">The account.</param>
    public static string Account(Guid accountId) => accountId.ToString("N");

    /// <summary>
    /// The day's balance in the view.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="view">The view, see <see cref="Spending"/>, <see cref="Everything"/> and
    /// <see cref="Account"/>.</param>
    public static decimal BalanceOn(ForecastDay day, string view)
    {
        if (view == Spending)
        {
            return day.SpendableBalance;
        }

        if (view == Everything)
        {
            return day.Balance;
        }

        ForecastAccountBalance? account = day.Accounts.Find(x => Account(x.AccountId) == view);

        return account?.Balance ?? 0;
    }

    /// <summary>
    /// The days with money in or out in the view up to <paramref name="until"/>, each with its lines and balance.
    /// Budgets' spending is left out of the lines, as it's a little every day, but it's in the balances.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="view">The view.</param>
    /// <param name="until">The last day to list.</param>
    public static IReadOnlyList<ForecastDayRow> Rows(CashFlowForecast forecast, string view, DateOnly until)
    {
        List<ForecastDayRow> rows = [];

        foreach (ForecastDay day in forecast.Days.Where(x => x.Date <= until))
        {
            List<ForecastLine> lines = Lines(forecast, day, view);

            if (lines.Count > 0)
            {
                rows.Add(new ForecastDayRow(day.Date, BalanceOn(day, view), lines));
            }
        }

        return rows;
    }

    /// <summary>
    /// The day's money in and out in the view, budgets left out.
    /// </summary>
    /// <param name="forecast">The forecast, for the accounts' names.</param>
    /// <param name="day">The day.</param>
    /// <param name="view">The view.</param>
    private static List<ForecastLine> Lines(CashFlowForecast forecast, ForecastDay day, string view)
    {
        List<ForecastLine> lines = [];

        foreach (ForecastDayItem item in day.Items.Where(static x => x.Kind != ForecastItemKind.Budget))
        {
            if (LineFor(forecast, item, view) is { } line)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    /// <summary>
    /// How an item shows in the view, null when it isn't in it. A move into the account viewed shows as money in.
    /// </summary>
    /// <param name="forecast">The forecast, for the accounts' names.</param>
    /// <param name="item">The item.</param>
    /// <param name="view">The view.</param>
    private static ForecastLine? LineFor(CashFlowForecast forecast, ForecastDayItem item, string view)
    {
        string from = AccountName(forecast, item.AccountId);
        string? to = null;

        if (item.MovedToAccountId is { } movedTo)
        {
            to = AccountName(forecast, movedTo);
        }

        if (view == Everything || (view == Spending && !IsSavings(forecast, item.AccountId)))
        {
            return new ForecastLine(item.Name, item.Amount, item.Kind, from, to);
        }

        if (view == Account(item.AccountId))
        {
            return new ForecastLine(item.Name, item.Amount, item.Kind, null, to);
        }

        if (item.MovedToAccountId is { } movedInto && view == Account(movedInto))
        {
            return new ForecastLine(item.Name, -item.Amount, item.Kind, from, null);
        }

        return null;
    }

    /// <summary>
    /// Whether the account is a savings account.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="accountId">The account.</param>
    private static bool IsSavings(CashFlowForecast forecast, Guid accountId) =>
        forecast.Accounts.Exists(x => x.AccountId == accountId && x.IsSavings);

    /// <summary>
    /// The account's name, or <c>Another account</c> for one the forecast doesn't follow.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="accountId">The account.</param>
    private static string AccountName(CashFlowForecast forecast, Guid accountId) =>
        forecast.Accounts.Find(x => x.AccountId == accountId)?.Name ?? "Another account";
}
