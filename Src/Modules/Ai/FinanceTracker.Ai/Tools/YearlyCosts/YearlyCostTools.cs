using System.ComponentModel;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.YearlyCosts;
using YearlyCostList = FinanceTracker.Contracts.YearlyCosts.YearlyCosts;

namespace FinanceTracker.Ai.Tools.YearlyCosts;

/// <summary>
/// Tools for the user's yearly costs.
/// </summary>
/// <param name="yearlyCostsService">Reads the yearly costs, the same as the Bills page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class YearlyCostTools(IYearlyCostsService yearlyCostsService, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with the yearly costs, saying how to read them.
    /// </summary>
    private const string HowToRead =
        "These are bills paid quarterly or yearly and yearly calendar events with an amount, including yearly " +
        "costs the user added by hand. What to put aside a month is what's still needed, the amount less what its " +
        "savings goal has, over the whole months left until it's due, so a late start asks more. The total is " +
        "what to put aside a month for them all. " + ToolText.FromPeople;

    /// <summary>
    /// Goes with no yearly costs.
    /// </summary>
    private const string NoCosts =
        "The user has no quarterly or yearly bills and no yearly events with an amount. Say that, and that they can " +
        "add a yearly cost on the Bills page.";

    /// <summary>
    /// The user's yearly costs.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_yearly_costs")]
    [Description("Lists the user's costs that come round less often than monthly, like car insurance or a TV " +
        "licence: each one's next date and amount, what to put aside a month to have it by then, and the savings " +
        "goal doing so. Answers questions like what's coming up this year and how much to save for it.")]
    public async Task<YearlyCostsSummary> GetYearlyCostsAsync(CancellationToken cancellationToken = default)
    {
        YearlyCostList costs = await yearlyCostsService.GetYearlyCostsAsync(cancellationToken);
        string link = pageLinks.For(ToolLinks.Bills);

        if (costs.Costs.Count == 0)
        {
            return new YearlyCostsSummary(0, [], NoCosts, link);
        }

        List<YearlyCostFound> found = [.. costs.Costs.Take(ToolText.MostRows).Select(ToFound)];

        return new YearlyCostsSummary(costs.SetAsidePerMonth, found, HowToRead, link);
    }

    /// <summary>
    /// What a model sees of a cost.
    /// </summary>
    /// <param name="cost">The cost.</param>
    private static YearlyCostFound ToFound(YearlyCost cost) => new(cost.Name, cost.Source, cost.Amount, cost.NextOn,
        cost.TimesAYear, cost.SetAsidePerMonth, cost.SavingsGoalName, cost.Saved);
}
