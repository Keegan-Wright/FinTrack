using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Infrastructure.Reviews;

/// <summary>
/// Small sums a review is made of.
/// </summary>
internal static class ReviewFigures
{
    /// <summary>
    /// How many of the biggest amounts spent a monthly review lists.
    /// </summary>
    public const int BiggestCount = 5;

    /// <summary>
    /// How many categories a year in review lists.
    /// </summary>
    public const int BiggestCategoryCount = 5;

    /// <summary>
    /// The balance on <paramref name="day"/>, the last point on or before it, null before the first.
    /// </summary>
    /// <param name="points">The balances, in any order.</param>
    /// <param name="day">The day.</param>
    public static decimal? AmountAt(IEnumerable<BalancePoint> points, DateOnly day) => points
        .Where(x => x.Date <= day)
        .OrderByDescending(static x => x.Date)
        .Select(static x => (decimal?)x.Amount)
        .FirstOrDefault();

    /// <summary>
    /// Net worth on <paramref name="day"/>, the last point on or before it, null before the first.
    /// </summary>
    /// <param name="points">Net worth over time, in any order.</param>
    /// <param name="day">The day.</param>
    public static decimal? NetWorthAt(IEnumerable<NetWorthPoint> points, DateOnly day) => points
        .Where(x => x.Date <= day)
        .OrderByDescending(static x => x.Date)
        .Select(static x => (decimal?)x.NetWorth)
        .FirstOrDefault();

    /// <summary>
    /// Whether <paramref name="transaction"/> is spending, money out that isn't a move between the user's accounts.
    /// Only in the app's currency, as money isn't converted.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool IsSpending(Transaction transaction) =>
        transaction.CountsAsIncomeOrSpending && decimal.IsNegative(transaction.Amount) &&
        AppCurrency.IsApps(transaction.Currency, CultureInfo.CurrentCulture);

    /// <summary>
    /// Whether the user has tagged <paramref name="transaction"/>, themselves, by a rule or in a split.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool IsTagged(Transaction transaction) =>
        transaction.CustomTags.Count > 0 || transaction.TagsFromRules.Count > 0 ||
        transaction.Splits.Any(static x => x.TagId is not null);

    /// <summary>
    /// How much of <paramref name="spending"/> is untagged, null when most of it is, so a user who doesn't tag isn't
    /// nagged about it.
    /// </summary>
    /// <param name="spending">The period's spending.</param>
    public static int? Untagged(IReadOnlyCollection<Transaction> spending)
    {
        int tagged = spending.Count(IsTagged);

        if (tagged * 2 <= spending.Count)
        {
            return null;
        }

        return spending.Count - tagged;
    }
}
