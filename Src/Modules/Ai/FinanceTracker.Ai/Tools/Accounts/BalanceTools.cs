using System.ComponentModel;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// Tools for the balances of the user's accounts over time.
/// </summary>
/// <param name="netWorthService">Reads the balances, the same as the accounts page.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="filterCheck">Checks the accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class BalanceTools(INetWorthService netWorthService, IAccountReader accountReader,
    IFilterCheck filterCheck, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// How many days a result gives every day's balance for at most, rather than month ends.
    /// </summary>
    private const int MostDays = 31;

    /// <summary>
    /// How many months a result goes back when the model doesn't say.
    /// </summary>
    private const int DefaultMonths = 12;

    /// <summary>
    /// Goes with balances for every day.
    /// </summary>
    private const string EveryDay =
        "Balances are at the end of each day there is one for. A day without one has the " +
        "balance of the last day before it.";

    /// <summary>
    /// Goes with balances for month ends.
    /// </summary>
    private const string MonthEnds =
        "Balances are the last of each month. For every day ask for 31 days or fewer.";

    /// <summary>
    /// Goes with no balances.
    /// </summary>
    private const string NoBalances =
        "FinTrack has no balances for those accounts and dates. Say that, rather than that they were zero.";

    /// <summary>
    /// The balances of the user's accounts over time.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The balances, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have.</returns>
    [AiTool("get_balance_history")]
    [Description("Gives the balances of the user's accounts over time, or on one day. Every day's for up to 31 days, " +
        "month ends for longer. For today's balances use list_accounts.")]
    public async Task<object> GetBalanceHistoryAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for the last 12 months.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today. For one day's balance give the same " +
            "as from.")]
        DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        DateOnly last = to ?? DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
        DateOnly first = from ?? last.AddMonths(-DefaultMonths);

        if (first > last)
        {
            return ToolText.DatesBackwards();
        }

        bool everyDay = last.DayNumber - first.DayNumber < MostDays;
        Dictionary<Guid, List<BalancePoint>> histories = [];

        // All of it, as the balance on the first day can be from any day before
        await foreach (AccountBalanceHistory history in netWorthService.GetBalanceHistoriesAsync(null,
            cancellationToken))
        {
            histories[history.AccountId] = history.Points;
        }

        List<BalanceFound> found = [];

        foreach (AccountInfo account in filters.Accounts ?? await accountReader.GetAccountsAsync(cancellationToken))
        {
            List<BalancePoint> points = Between(histories.GetValueOrDefault(account.Id, []), first, last);

            foreach (BalancePoint point in everyDay ? points : LastOfEachMonth(points))
            {
                found.Add(new BalanceFound(account.Name, account.Bank, point.Date, point.Amount, account.Currency,
                    point.IsDerived));
            }
        }

        // Newest first, so it's the oldest that are left out
        List<BalanceFound> newestFirst = found.OrderByDescending(static x => x.Date).ToList();

        return new BalanceHistory(newestFirst.Take(ToolText.MostRows).ToList(), found.Count > ToolText.MostRows,
            NoteFor(found, everyDay), pageLinks.For(ToolLinks.Accounts))
        {
            Period = ToolText.Period(first, last),
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// What to say about the balances.
    /// </summary>
    /// <param name="found">The balances.</param>
    /// <param name="everyDay">Whether they're for every day.</param>
    private static string NoteFor(List<BalanceFound> found, bool everyDay)
    {
        if (found.Count == 0)
        {
            return NoBalances;
        }

        return everyDay ? EveryDay : MonthEnds;
    }

    /// <summary>
    /// The balances from one day to another, starting with the one the first day had.
    /// </summary>
    /// <param name="points">The balances, oldest first.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    private static List<BalancePoint> Between(List<BalancePoint> points, DateOnly first, DateOnly last)
    {
        List<BalancePoint> between = points.FindAll(x => x.Date >= first && x.Date <= last);
        bool startsOnFirst = between.Count > 0 && between[0].Date == first;
        BalancePoint? before = points.FindLast(x => x.Date < first);

        if (!startsOnFirst && before is not null)
        {
            between.Insert(0, before);
        }

        return between;
    }

    /// <summary>
    /// The last balance of each month.
    /// </summary>
    /// <param name="points">The balances, oldest first.</param>
    private static List<BalancePoint> LastOfEachMonth(List<BalancePoint> points) => points
        .GroupBy(static x => (x.Date.Year, x.Date.Month))
        .Select(static x => x.Last())
        .ToList();
}
