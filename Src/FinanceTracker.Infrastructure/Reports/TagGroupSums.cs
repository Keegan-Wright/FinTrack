using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Works out the needs, wants and savings view, see
/// <see cref="Contracts.Services.IReportService.GetTagGroupReportAsync"/>.
/// </summary>
internal static class TagGroupSums
{
    /// <summary>
    /// The order a transaction's tags are looked through for its group, when they're in more than one.
    /// </summary>
    private static readonly TagGroup[] GroupOrder = [TagGroup.Need, TagGroup.Want, TagGroup.Savings];

    /// <summary>
    /// What <paramref name="transaction"/> adds to each group. A split one by each part's tag, a part without a
    /// grouped tag counts as none. Anything else all in the first of need, want and savings its tags are in. A transfer
    /// only counts towards savings, so moving money between the user's own accounts isn't spending.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="groups">The groups of the tags in view, by tag id. Tags in none aren't there.</param>
    public static IEnumerable<GroupedAmount> Of(ITransactionFacts transaction,
        IReadOnlyDictionary<Guid, TagGroup> groups)
    {
        IEnumerable<GroupedAmount> amounts = Parts(transaction, groups);

        if (transaction.CountsAsIncomeOrSpending)
        {
            return amounts;
        }

        return amounts.Where(static x => x.Group == TagGroup.Savings);
    }

    /// <summary>
    /// Each month from the first with money in or out to the last, oldest first, with the gaps between filled.
    /// </summary>
    /// <param name="transactions">The transactions, transfers included.</param>
    /// <param name="groups">The groups of the tags in view, by tag id.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static List<TagGroupReportMonth> Months(IEnumerable<ITransactionFacts> transactions,
        IReadOnlyDictionary<Guid, TagGroup> groups, PayCalendar calendar, TimeZoneInfo timeZone)
    {
        Dictionary<PayPeriod, MonthSums> byPeriod = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            PayPeriod containing = calendar.Containing(transaction.OccurredAt.LocalDayIn(timeZone));

            if (!byPeriod.TryGetValue(containing, out MonthSums? sums))
            {
                sums = new MonthSums();
                byPeriod[containing] = sums;
            }

            sums.Add(transaction, Of(transaction, groups));
        }

        if (byPeriod.Count == 0)
        {
            return [];
        }

        List<TagGroupReportMonth> months = [];
        PayPeriod last = byPeriod.Keys.MaxBy(static x => x.Start);
        PayPeriod period = byPeriod.Keys.MinBy(static x => x.Start);

        while (period.Start <= last.Start)
        {
            months.Add(ToMonth(period, byPeriod.GetValueOrDefault(period) ?? new MonthSums()));
            period = Next(calendar, period);
        }

        return months;
    }

    /// <summary>
    /// The parts of <paramref name="transaction"/> and their groups, before transfers are left out.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="groups">The groups of the tags in view, by tag id.</param>
    private static IEnumerable<GroupedAmount> Parts(ITransactionFacts transaction,
        IReadOnlyDictionary<Guid, TagGroup> groups)
    {
        if (!transaction.IsSplit)
        {
            return [new GroupedAmount(FirstGroup(transaction.CustomClassificationIds, groups), transaction.Amount)];
        }

        return transaction.Splits.Select(x => new GroupedAmount(GroupOf(x.TagId, groups), x.Amount));
    }

    /// <summary>
    /// The first of need, want and savings that one of <paramref name="tagIds"/> is in, null for none.
    /// </summary>
    /// <param name="tagIds">The tags.</param>
    /// <param name="groups">The groups of the tags in view, by tag id.</param>
    private static TagGroup? FirstGroup(IReadOnlyCollection<Guid> tagIds, IReadOnlyDictionary<Guid, TagGroup> groups)
    {
        HashSet<TagGroup> found = tagIds.Select(x => GroupOf(x, groups)).OfType<TagGroup>().ToHashSet();

        foreach (TagGroup group in GroupOrder)
        {
            if (found.Contains(group))
            {
                return group;
            }
        }

        return null;
    }

    /// <param name="tagId">The tag, null for none.</param>
    /// <param name="groups">The groups of the tags in view, by tag id.</param>
    private static TagGroup? GroupOf(Guid? tagId, IReadOnlyDictionary<Guid, TagGroup> groups)
    {
        if (tagId is { } id && groups.TryGetValue(id, out TagGroup group))
        {
            return group;
        }

        return null;
    }

    /// <summary>
    /// The period after <paramref name="period"/>.
    /// </summary>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period.</param>
    private static PayPeriod Next(PayCalendar calendar, PayPeriod period)
    {
        if (period.Month == 12)
        {
            return calendar.Named(period.Year + 1, 1);
        }

        return calendar.Named(period.Year, period.Month + 1);
    }

    /// <param name="period">The month's period.</param>
    /// <param name="sums">What was added up in it.</param>
    private static TagGroupReportMonth ToMonth(PayPeriod period, MonthSums sums) => new()
    {
        Year = period.Year,
        MonthNumber = period.Month,
        Start = period.Start,
        End = period.End,
        MoneyIn = sums.MoneyIn,
        Needs = Spent(sums.Needs),
        Wants = Spent(sums.Wants),
        Savings = Spent(sums.Savings),
        Other = sums.Other
    };

    /// <summary>
    /// A group's money out less its money back, as a positive amount, never below 0.
    /// </summary>
    /// <param name="signed">The group's amounts added up, negative is money out.</param>
    private static decimal Spent(decimal signed) => Math.Max(0m, -signed);
}
