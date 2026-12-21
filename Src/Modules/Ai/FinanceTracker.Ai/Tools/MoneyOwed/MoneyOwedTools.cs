using System.ComponentModel;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.MoneyOwed;

/// <summary>
/// Tools for money the user expects back for a payment, e.g. a refund or a friend paying their share.
/// </summary>
/// <param name="moneyOwedService">Reads what's expected back, the same as the Owed to you page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class MoneyOwedTools(IMoneyOwedService moneyOwedService, PageLinks pageLinks)
{
    /// <summary>
    /// Money the user expects back, and what came back.
    /// </summary>
    /// <param name="includeBack">Whether to give what came back too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What's expected back.</returns>
    [AiTool("get_money_owed")]
    [Description("Lists money the user expects back for payments, e.g. refunds or friends paying their share: how " +
        "much, from whom, the day it's due and whether it's late, with the total still to come. FinTrack ticks one " +
        "off when the money comes in. Use it for questions like who still owes the user money.")]
    public async Task<MoneyOwedSummary> GetMoneyOwedAsync(
        [Description("Whether to list what already came back too. Leave out for only what's still to come.")]
        bool includeBack = false,
        CancellationToken cancellationToken = default)
    {
        List<OwedMoney> all = await moneyOwedService.GetOwedAsync(cancellationToken).ToListAsync(cancellationToken);
        List<OwedMoney> waiting = all.Where(static x => x.BackOn is null).ToList();

        // The service gives what's still to come first, so leaving out what came back keeps the order
        List<OwedMoney> shown = waiting;

        if (includeBack)
        {
            shown = all;
        }

        List<OwedFound> owed = shown
            .Take(ToolText.MostRows)
            .Select(static x => new OwedFound(x.Description, x.PaidOn, x.Paid, x.Amount, x.From, x.DueOn, x.IsLate,
                x.BackOn, x.BackDescription, x.TickedOff))
            .ToList();

        return new MoneyOwedSummary(waiting.Sum(static x => x.Amount), waiting.Count(static x => x.IsLate), owed,
            shown.Count > ToolText.MostRows, pageLinks.For(ToolLinks.MoneyOwed))
        {
            Note = Note(all, waiting, includeBack)
        };
    }

    /// <summary>
    /// Says when nothing is expected back, or nothing is still to come.
    /// </summary>
    /// <param name="all">Everything expected back, still to come or not.</param>
    /// <param name="waiting">What's still to come.</param>
    /// <param name="includeBack">Whether what came back was asked for.</param>
    private static string? Note(List<OwedMoney> all, List<OwedMoney> waiting, bool includeBack)
    {
        if (all.Count == 0)
        {
            return "The user has no money expected back in FinTrack. Say they can choose Expecting money back on " +
                   "a payment on the Transactions page.";
        }

        if (waiting.Count == 0 && !includeBack)
        {
            return "Nothing is still to come back. Call again with includeBack for what came back.";
        }

        return null;
    }
}
