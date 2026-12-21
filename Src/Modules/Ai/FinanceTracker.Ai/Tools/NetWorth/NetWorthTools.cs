using System.ComponentModel;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// Tools for the user's net worth.
/// </summary>
/// <param name="netWorthService">Reads the net worth, the same as the net worth page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class NetWorthTools(INetWorthService netWorthService, PageLinks pageLinks)
{
    /// <summary>
    /// How many months of history a result holds at most.
    /// </summary>
    private const int MostMonths = 24;

    /// <summary>
    /// Goes with a result whose history is too short for the change this year, which is left out of it.
    /// </summary>
    private const string NoEarlierYear =
        "There's no history from before this year, so the change this year isn't known. Give the change since the " +
        "history starts instead, saying the day it starts.";

    /// <summary>
    /// Goes with a result with only a day of history.
    /// </summary>
    private const string OneDay = "The history has only just started, so there's no change to give yet.";

    /// <summary>
    /// Goes with a result without any history.
    /// </summary>
    private const string NoHistory =
        "There are no balances yet, so the net worth isn't known. Say that, rather than that it's zero.";

    /// <summary>
    /// The user's net worth now and month by month.
    /// </summary>
    /// <param name="from">The first day of monthly values.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_net_worth")]
    [Description("Shows the user's net worth: today's, what makes it up, how it's changed this month, this year " +
        "and since its history starts, and its value at the end of each month. Accounts in another currency " +
        "aren't counted, they're listed apart in theirs.")]
    public async Task<NetWorthSummary> GetNetWorthAsync(
        [Description("The first day of monthly values, as yyyy-MM-dd. Leave out for all of them.")] DateOnly? from =
            null,
        CancellationToken cancellationToken = default)
    {
        // All of it whatever was asked for, to know where the history really starts
        NetWorthHistory history = await netWorthService.GetNetWorthAsync(null, cancellationToken);
        List<NetWorthPoint> points = history.Points.OrderBy(static x => x.Date).ToList();
        List<NetWorthMonth> months = MonthEnds(points);
        NetWorthMonth? now = months.Count > 0 ? months[^1] : null;

        List<NetWorthPart> parts = history.Breakdown
            .Select(static x => new NetWorthPart(x.Name, x.Kind, x.Amount))
            .ToList();

        List<NetWorthMonth> asked = months.Where(x => from is null || x.Date >= from).ToList();

        return new NetWorthSummary(now, history.ChangeThisMonth, history.ChangeThisYear,
            points.FirstOrDefault()?.Date, ChangeSinceStart(points), NoteFor(history, points), parts,
            asked.TakeLast(MostMonths).ToList(), pageLinks.For(ToolLinks.NetWorth))
        {
            NotCounted = history.InOtherCurrencies
                .Select(static x => new NetWorthOtherCurrency(x.Name, x.Kind, x.Amount, x.Currency ?? string.Empty))
                .ToList()
        };
    }

    /// <summary>
    /// The latest net worth less the first, null without two days.
    /// </summary>
    /// <param name="points">The history, oldest first.</param>
    private static decimal? ChangeSinceStart(List<NetWorthPoint> points)
    {
        if (points.Count < 2)
        {
            return null;
        }

        return points[^1].NetWorth - points[0].NetWorth;
    }

    /// <summary>
    /// What to say about a history that's empty, or too short for the change this year, null when it's neither.
    /// </summary>
    /// <param name="history">The net worth.</param>
    /// <param name="points">The history, oldest first.</param>
    private static string? NoteFor(NetWorthHistory history, List<NetWorthPoint> points)
    {
        if (points.Count == 0)
        {
            return NoHistory;
        }

        if (history.ChangeThisYear is not null)
        {
            return null;
        }

        return points.Count == 1 ? OneDay : NoEarlierYear;
    }

    /// <summary>
    /// The last point of each month, oldest first.
    /// </summary>
    /// <param name="points">The history, oldest first, a point a day or so.</param>
    private static List<NetWorthMonth> MonthEnds(List<NetWorthPoint> points)
    {
        List<NetWorthMonth> months = [];

        foreach (IGrouping<(int Year, int Month), NetWorthPoint> month in points
            .GroupBy(static x => (x.Date.Year, x.Date.Month)))
        {
            NetWorthPoint last = month.Last();
            months.Add(new NetWorthMonth(last.Date, last.Assets, last.Liabilities, last.NetWorth));
        }

        return months;
    }
}
