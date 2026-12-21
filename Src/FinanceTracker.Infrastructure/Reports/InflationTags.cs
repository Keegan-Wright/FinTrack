using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Transactions;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// The tags in the inflation report, by all that was spent on each. Only those spent on in both periods, as one first
/// used this year would look like a rise.
/// </summary>
/// <param name="Headline">What was spent on them, each transaction once, null when there are none.</param>
/// <param name="Compared">The tags spent on in both periods, the most spent first.</param>
internal sealed record InflationTags(InflationFigure? Headline, List<InflationTag> Compared)
{
    /// <param name="transactions">The transactions over both periods, transfers left out.</param>
    /// <param name="tags">The tags filtered by, none for all.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    /// <param name="periods">The periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static InflationTags Build(IReadOnlyCollection<ITransactionFacts> transactions,
        IReadOnlyCollection<string>? tags, IReadOnlyDictionary<Guid, string> customTags, InflationPeriods periods,
        TimeZoneInfo timeZone)
    {
        List<ITransactionFacts> inNow = Within(transactions, periods.From, periods.To, timeZone);
        List<ITransactionFacts> inEarlier = Within(transactions, periods.EarlierFrom, periods.EarlierTo, timeZone);
        Dictionary<string, decimal> now = ByTag(inNow, tags, customTags);
        Dictionary<string, decimal> earlier = ByTag(inEarlier, tags, customTags);

        List<InflationTag> compared = now
            .Where(x => earlier.ContainsKey(x.Key))
            .Select(x => new InflationTag { Tag = x.Key, Before = earlier[x.Key], Now = x.Value })
            .OrderByDescending(static x => x.Now)
            .ThenBy(static x => x.Tag, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (compared.Count == 0)
        {
            return new InflationTags(null, compared);
        }

        HashSet<string> inBoth = compared.Select(static x => x.Tag).ToHashSet();
        InflationFigure headline = new()
        {
            Before = Total(inEarlier, inBoth, customTags), Now = Total(inNow, inBoth, customTags)
        };

        return new InflationTags(headline, compared);
    }

    /// <summary>
    /// The transactions from <paramref name="from"/> to <paramref name="to"/> where the user is.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static List<ITransactionFacts> Within(IEnumerable<ITransactionFacts> transactions, DateOnly from,
        DateOnly to, TimeZoneInfo timeZone)
    {
        List<ITransactionFacts> within = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);

            if (day >= from && day <= to)
            {
                within.Add(transaction);
            }
        }

        return within;
    }

    /// <summary>
    /// What was spent on each tag. A transaction with several counts towards each, a split one only with its parts.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="tags">The tags filtered by, none for all.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    private static Dictionary<string, decimal> ByTag(IEnumerable<ITransactionFacts> transactions,
        IReadOnlyCollection<string>? tags, IReadOnlyDictionary<Guid, string> customTags)
    {
        Dictionary<string, decimal> spent = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            foreach (string tag in TransactionCriteria.GetTags(transaction, customTags).Distinct())
            {
                if (tags is { Count: > 0 } && !tags.Contains(tag))
                {
                    continue;
                }

                decimal amount = ReportService.Matching(transaction, [tag], customTags).Amount;

                if (decimal.IsNegative(amount))
                {
                    spent[tag] = spent.GetValueOrDefault(tag) - amount;
                }
            }
        }

        return spent;
    }

    /// <summary>
    /// What was spent on any of <paramref name="tags"/>, each transaction once.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    private static decimal Total(IEnumerable<ITransactionFacts> transactions, HashSet<string> tags,
        IReadOnlyDictionary<Guid, string> customTags)
    {
        decimal total = 0m;

        foreach (ITransactionFacts transaction in transactions)
        {
            if (!TransactionCriteria.GetTags(transaction, customTags).Any(tags.Contains))
            {
                continue;
            }

            decimal amount = ReportService.Matching(transaction, tags, customTags).Amount;

            if (decimal.IsNegative(amount))
            {
                total -= amount;
            }
        }

        return total;
    }
}
