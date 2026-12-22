using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.YearlyCosts;

namespace FinanceTracker.Client.Components.YearlyCosts;

/// <summary>
/// How yearly costs read on the Bills page.
/// </summary>
public static class YearlyCostText
{
    /// <summary>
    /// e.g. <c>£58.00 a month covers these 6 by their dates</c>, or <c>… covers this by its date</c> for one.
    /// </summary>
    /// <param name="costs">The yearly costs.</param>
    public static string Covers(Contracts.YearlyCosts.YearlyCosts costs)
    {
        ArgumentNullException.ThrowIfNull(costs);
        string amount = CurrencyFormatter.Format(costs.SetAsidePerMonth);

        if (costs.Costs.Count == 1)
        {
            return $"{amount} a month covers this by its date";
        }

        return $"{amount} a month covers these {costs.Costs.Count} by their dates";
    }

    /// <summary>
    /// e.g. <c>Due 21 Mar · Yearly</c> or <c>Due 1 Jan · Quarterly</c>.
    /// </summary>
    /// <param name="cost">The cost.</param>
    /// <param name="today">Today where the user is.</param>
    public static string Due(YearlyCost cost, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(cost);
        string often = cost.TimesAYear == 4 ? "Quarterly" : "Yearly";

        return $"Due {BillText.Day(cost.NextOn, today)} · {often}";
    }

    /// <summary>
    /// e.g. <c>£53.34 a month</c>, or <c>Covered</c> once its goal has it all.
    /// </summary>
    /// <param name="cost">The cost.</param>
    public static string SetAside(YearlyCost cost)
    {
        ArgumentNullException.ThrowIfNull(cost);

        if (cost.SetAsidePerMonth <= 0)
        {
            return "Covered";
        }

        return $"{CurrencyFormatter.Format(cost.SetAsidePerMonth)} a month";
    }

    /// <summary>
    /// e.g. <c>Saving in Car insurance, £120.00 so far</c>, or <c>No savings goal</c>.
    /// </summary>
    /// <param name="cost">The cost.</param>
    public static string Goal(YearlyCost cost)
    {
        ArgumentNullException.ThrowIfNull(cost);

        if (cost.SavingsGoalId is null)
        {
            return "No savings goal";
        }

        string name = cost.SavingsGoalName ?? "a goal";

        return $"Saving in {name}, {CurrencyFormatter.Format(cost.Saved)} so far";
    }
}
