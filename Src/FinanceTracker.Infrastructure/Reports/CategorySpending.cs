using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Transactions;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// What was spent on each category in each period, worked out in one pass for trends and comparisons. Counted as the
/// tag breakdown counts it, so the figures agree with it.
/// </summary>
internal static class CategorySpending
{
    /// <summary>
    /// Each period's spending by category, as amounts above 0. A transaction with several categories counts towards
    /// each, a split one only with its parts that carry the category. Money back isn't taken off.
    /// </summary>
    /// <param name="transactions">The transactions, transfers left out.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static Dictionary<PayPeriod, Dictionary<string, decimal>> ByPeriod(
        IEnumerable<ITransactionFacts> transactions, IReadOnlyDictionary<Guid, string> customTags,
        PayCalendar calendar, TimeZoneInfo timeZone)
    {
        Dictionary<PayPeriod, Dictionary<string, decimal>> byPeriod = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            PayPeriod period = calendar.Containing(transaction.OccurredAt.LocalDayIn(timeZone));

            if (!byPeriod.TryGetValue(period, out Dictionary<string, decimal>? spent))
            {
                spent = [];
                byPeriod[period] = spent;
            }

            foreach (string category in TransactionCriteria.GetTags(transaction, customTags).Distinct())
            {
                decimal amount = ReportService.Matching(transaction, [category], customTags).Amount;

                if (decimal.IsNegative(amount))
                {
                    spent[category] = spent.GetValueOrDefault(category) - amount;
                }
            }
        }

        return byPeriod;
    }

    /// <summary>
    /// All the spending in each period, each transaction counted once whatever its categories. Filtered by tags, a
    /// split one adds only its parts with one of them, as in the other reports.
    /// </summary>
    /// <param name="transactions">The transactions, transfers left out.</param>
    /// <param name="tags">The tags filtered by, none for all.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static Dictionary<PayPeriod, decimal> TotalByPeriod(IEnumerable<ITransactionFacts> transactions,
        IReadOnlyCollection<string>? tags, IReadOnlyDictionary<Guid, string> customTags, PayCalendar calendar,
        TimeZoneInfo timeZone)
    {
        Dictionary<PayPeriod, decimal> totals = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            decimal amount = ReportService.Matching(transaction, tags, customTags).Amount;

            if (!decimal.IsNegative(amount))
            {
                continue;
            }

            PayPeriod period = calendar.Containing(transaction.OccurredAt.LocalDayIn(timeZone));
            totals[period] = totals.GetValueOrDefault(period) - amount;
        }

        return totals;
    }
}
