using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Budgets;

/// <summary>
/// How one-off budgets read on screen, with their days, what's spent and left, the pace, and how they went.
/// </summary>
public static class OneOffBudgetText
{
    /// <summary>
    /// e.g. <c>£1,420.00 of £1,500.00</c>.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    public static string SpentOf(OneOffBudgetStatus status) =>
        $"{CurrencyFormatter.Format(status.Spent)} of {CurrencyFormatter.Format(status.Total)}";

    /// <summary>
    /// e.g. <c>£80.00 left</c> or <c>£30.00 over</c>, and <c>£80.00 under</c> or <c>On budget</c> once it's ended.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    public static string Remaining(OneOffBudgetStatus status)
    {
        if (status.Remaining < 0)
        {
            return $"{CurrencyFormatter.Format(-status.Remaining)} over";
        }

        string remaining = CurrencyFormatter.Format(status.Remaining);

        if (status.State != OneOffBudgetState.Ended)
        {
            return $"{remaining} left";
        }

        return status.Remaining == 0 ? "On budget" : $"{remaining} under";
    }

    /// <summary>
    /// Its days and where it is in them, e.g. <c>1 Jun – 14 Jun · Day 3 of 14</c> or
    /// <c>1 Jun – 14 Jun · Starts in 12 days</c>.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    /// <param name="today">Today where the user is.</param>
    public static string Dates(OneOffBudgetStatus status, DateOnly today)
    {
        string dates = $"{BillText.Day(status.StartsOn, today)} – {BillText.Day(status.EndsOn, today)}";

        return status.State switch
        {
            OneOffBudgetState.Upcoming => $"{dates} · {StartsIn(status.StartsOn, today)}",
            OneOffBudgetState.Running => $"{dates} · {DayOf(status, today)}",
            _ => dates
        };
    }

    /// <param name="startsOn">Its first day.</param>
    /// <param name="today">Today where the user is.</param>
    private static string StartsIn(DateOnly startsOn, DateOnly today)
    {
        int days = startsOn.DayNumber - today.DayNumber;

        return days <= 1 ? "Starts tomorrow" : $"Starts in {days} days";
    }

    /// <param name="status">A running budget's status.</param>
    /// <param name="today">Today where the user is.</param>
    private static string DayOf(OneOffBudgetStatus status, DateOnly today)
    {
        int days = status.EndsOn.DayNumber - status.StartsOn.DayNumber + 1;
        int day = Math.Clamp(today.DayNumber - status.StartsOn.DayNumber + 1, 1, days);

        return day == days ? "Last day" : $"Day {day} of {days}";
    }

    /// <summary>
    /// What was spent before its first day, null when nothing was.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    public static string? PaidBefore(OneOffBudgetStatus status)
    {
        if (status.PaidBefore <= 0)
        {
            return null;
        }

        string paid = CurrencyFormatter.Format(status.PaidBefore);

        return status.State == OneOffBudgetState.Upcoming ? $"{paid} paid ahead" : $"{paid} paid before it started";
    }

    /// <summary>
    /// What's saved up for it, e.g. <c>£400.00 saved in Holiday fund</c>, with what to save a month while it's still to
    /// start. Null without a goal, or once it's ended.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    public static string? SavedFor(OneOffBudgetStatus status)
    {
        if (status.SavingsGoalName is null || status.State == OneOffBudgetState.Ended)
        {
            return null;
        }

        string saved = $"{CurrencyFormatter.Format(status.Saved)} saved in {status.SavingsGoalName}";

        return status.SetAsidePerMonth > 0
            ? $"{saved}, {CurrencyFormatter.Format(status.SetAsidePerMonth)} a month needed"
            : saved;
    }

    /// <summary>
    /// For screen readers, e.g. <c>Trip to Spain, £1,420.00 of £1,500.00 spent</c>.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    public static string BarLabel(OneOffBudgetStatus status) => $"{status.Name}, {SpentOf(status)} spent";

    /// <summary>
    /// A link to the transactions with its tags, on its accounts, on the days it counts. Null when it covers nothing,
    /// or only tags or accounts that can't be named, as the link would show everything.
    /// </summary>
    /// <param name="status">The budget's status.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="ownTagNames">The user's tags by id, for their own budget. Someone else's names its own.</param>
    public static string? TransactionsLink(OneOffBudgetStatus status, Budget budget,
        IReadOnlyDictionary<Guid, string> ownTagNames)
    {
        IReadOnlyDictionary<Guid, string> tagNames = budget.SharedBy is null ? ownTagNames : budget.TagNames;
        List<string> tags = budget.TagIds.Where(tagNames.ContainsKey).Select(x => tagNames[x]).Distinct().ToList();
        List<Guid> accounts = budget.AccountIds.Where(budget.AccountNames.ContainsKey).ToList();

        bool tagsMissing = budget.TagIds.Count > 0 && tags.Count == 0;
        bool accountsMissing = budget.AccountIds.Count > 0 && accounts.Count == 0;

        if (status.CoversNothing || tagsMissing || accountsMissing)
        {
            return null;
        }

        TransactionFilterLink link = new()
        {
            From = status.CountsFrom,
            To = status.EndsOn,
            Tags = tags,
            AccountIds = accounts
        };

        return $"Transactions{link.Write()}";
    }
}
