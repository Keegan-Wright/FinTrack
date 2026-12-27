using FinanceTracker.Domain.Budgeting;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// A monthly budget in another app, or going to one.
/// </summary>
/// <param name="Name">What it's called.</param>
/// <param name="Tags">The categories or tags it covers.</param>
/// <param name="Limits">What it allowed each month from when, oldest first.</param>
/// <param name="Rollover">What it carries into the next month.</param>
internal sealed record AppBudget(string Name, List<string> Tags, List<BudgetLimit> Limits, RolloverMode Rollover)
{
    /// <summary>
    /// The accounts it only covers, none for every account.
    /// </summary>
    public List<string> Accounts { get; init; } = [];

    /// <summary>
    /// What it allows now.
    /// </summary>
    public decimal MonthlyLimit => Limits[^1].Amount;

    /// <summary>
    /// What it allowed in <paramref name="month"/>, 0 before it started.
    /// </summary>
    /// <param name="month">The month.</param>
    public decimal LimitIn(BudgetMonth month) => Limits.LastOrDefault(x => x.Month <= month)?.Amount ?? 0;

    /// <summary>
    /// Whether it covers spending under any of <paramref name="tags"/> on <paramref name="account"/>.
    /// </summary>
    /// <param name="tags">The spending's tags.</param>
    /// <param name="account">The account it was on.</param>
    public bool Covers(IEnumerable<string> tags, string account)
    {
        if (Accounts.Count > 0 && !Accounts.Contains(account))
        {
            return false;
        }

        return Tags.Count == 0 || tags.Any(Tags.Contains);
    }
}
