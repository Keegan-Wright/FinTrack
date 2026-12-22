namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// Forecasts the user's balances day by day from today's, adding what's expected in and taking what's expected out.
/// </summary>
/// <remarks>
/// Safe to spend is the lowest balance before the next payday, savings accounts left out and less the user's buffer,
/// shared over the days until then. Budgets' spending is already in the forecast, so it's what's spare on top.
/// </remarks>
public static class CashFlowForecaster
{
    /// <summary>
    /// The forecast from <paramref name="inputs"/>.
    /// </summary>
    /// <param name="inputs">What it works from.</param>
    /// <exception cref="ArgumentOutOfRangeException">It ends before it starts.</exception>
    public static CashFlowForecast Forecast(ForecastInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentOutOfRangeException.ThrowIfLessThan(inputs.Until, inputs.Today);

        Dictionary<Guid, ForecastAccount> accounts = inputs.Accounts.ToDictionary(static x => x.Id);
        Dictionary<Guid, decimal> balances = inputs.Accounts.ToDictionary(static x => x.Id, static x => x.Balance);
        ILookup<DateOnly, ForecastItem> byDay = ItemsIn(inputs, accounts).ToLookup(static x => x.On);

        List<ForecastDay> days = [];

        for (DateOnly day = inputs.Today; day <= inputs.Until; day = day.AddDays(1))
        {
            List<ForecastItem> items = [.. byDay[day]];

            foreach (ForecastItem item in items)
            {
                Apply(balances, accounts, item);
            }

            days.Add(new ForecastDay(day, balances.Values.Sum(), Spendable(balances, accounts),
                new Dictionary<Guid, decimal>(balances), items));
        }

        return Summarise(inputs, days);
    }

    /// <summary>
    /// The day before the next payday, or the end of today's month without one, never past the forecast.
    /// </summary>
    /// <param name="inputs">What the forecast works from.</param>
    public static DateOnly SpendUntil(ForecastInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        DateOnly until = EndOfMonth(inputs.Today);

        if (inputs.NextPayday is { } payday && payday > inputs.Today)
        {
            until = payday.AddDays(-1);
        }

        if (until > inputs.Until)
        {
            return inputs.Until;
        }

        return until;
    }

    /// <summary>
    /// The items in the forecast and the spreads' share of each day, leaving out any for an account it doesn't
    /// follow.
    /// </summary>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="accounts">The accounts followed, by id.</param>
    private static IEnumerable<ForecastItem> ItemsIn(ForecastInputs inputs, Dictionary<Guid, ForecastAccount> accounts)
    {
        IEnumerable<ForecastItem> spread = inputs.Spreads.SelectMany(x => Daily(x, inputs.Today, inputs.Until));

        return inputs.Items.Concat(spread)
            .Where(x => x.On >= inputs.Today && x.On <= inputs.Until && accounts.ContainsKey(x.AccountId));
    }

    /// <summary>
    /// A spread's share of each of its days in the forecast, in whole pence, the last day taking what's left over so
    /// they add up to it.
    /// </summary>
    /// <param name="spread">The spread.</param>
    /// <param name="today">The first day forecast.</param>
    /// <param name="until">The last day forecast.</param>
    private static IEnumerable<ForecastItem> Daily(ForecastSpread spread, DateOnly today, DateOnly until)
    {
        DateOnly from = spread.From;

        if (from < today)
        {
            from = today;
        }

        if (spread.Amount <= 0 || spread.To < from)
        {
            yield break;
        }

        int dayCount = spread.To.DayNumber - from.DayNumber + 1;
        decimal perDay = Math.Round(spread.Amount / dayCount, 2, MidpointRounding.ToZero);
        decimal given = 0;

        for (DateOnly day = from; day <= spread.To && day <= until; day = day.AddDays(1))
        {
            decimal share = perDay;

            if (day == spread.To)
            {
                share = spread.Amount - given;
            }

            given += share;

            if (share > 0)
            {
                yield return new ForecastItem(day, spread.AccountId, -share, spread.Name, spread.Kind);
            }
        }
    }

    /// <summary>
    /// Adds an item to its account's balance, and money moved to another account followed to that one.
    /// </summary>
    /// <param name="balances">Each account's balance so far.</param>
    /// <param name="accounts">The accounts followed, by id.</param>
    /// <param name="item">The item.</param>
    private static void Apply(Dictionary<Guid, decimal> balances, Dictionary<Guid, ForecastAccount> accounts,
        ForecastItem item)
    {
        balances[item.AccountId] += item.Amount;

        if (item.MovedTo is { } movedTo && movedTo != item.AccountId && accounts.ContainsKey(movedTo))
        {
            balances[movedTo] -= item.Amount;
        }
    }

    /// <summary>
    /// Every account but savings together.
    /// </summary>
    /// <param name="balances">Each account's balance.</param>
    /// <param name="accounts">The accounts followed, by id.</param>
    private static decimal Spendable(Dictionary<Guid, decimal> balances, Dictionary<Guid, ForecastAccount> accounts) =>
        balances.Where(x => !accounts[x.Key].IsSavings).Sum(static x => x.Value);

    /// <summary>
    /// The forecast with its lowest point and safe to spend up to <see cref="SpendUntil"/>.
    /// </summary>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="days">Each day forecast.</param>
    private static CashFlowForecast Summarise(ForecastInputs inputs, List<ForecastDay> days)
    {
        DateOnly spendUntil = SpendUntil(inputs);
        List<ForecastDay> window = [.. days.Where(x => x.On <= spendUntil)];

        ForecastDay lowest = LowestBy(window, static x => x.Balance);
        ForecastDay lowestSpendable = LowestBy(window, static x => x.SpendableBalance);

        decimal spare = lowestSpendable.SpendableBalance - inputs.Buffer;
        decimal perDay = 0;

        if (spare > 0)
        {
            perDay = Math.Round(spare / window.Count, 2, MidpointRounding.ToZero);
        }

        ForecastDay? belowZero = window.Find(static x => x.SpendableBalance < 0);

        return new CashFlowForecast(days, inputs.NextPayday, spendUntil, lowest.Balance, lowest.On,
            lowestSpendable.SpendableBalance, lowestSpendable.On, perDay, belowZero?.On);
    }

    /// <summary>
    /// The first of <paramref name="days"/> with the lowest balance by <paramref name="balanceOf"/>.
    /// </summary>
    /// <param name="days">The days, oldest first, at least one.</param>
    /// <param name="balanceOf">Which balance to go by.</param>
    private static ForecastDay LowestBy(List<ForecastDay> days, Func<ForecastDay, decimal> balanceOf)
    {
        ForecastDay lowest = days[0];

        foreach (ForecastDay day in days)
        {
            if (balanceOf(day) < balanceOf(lowest))
            {
                lowest = day;
            }
        }

        return lowest;
    }

    /// <summary>
    /// The last day of <paramref name="day"/>'s month.
    /// </summary>
    /// <param name="day">A day in the month.</param>
    private static DateOnly EndOfMonth(DateOnly day) =>
        new(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month));
}
