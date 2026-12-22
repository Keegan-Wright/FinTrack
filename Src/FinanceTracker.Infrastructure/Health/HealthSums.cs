using FinanceTracker.Contracts.Health;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Reports;

namespace FinanceTracker.Infrastructure.Health;

/// <summary>
/// Works out the health figures month by month, see <see cref="Contracts.Services.IHealthService.GetHealthAsync"/>.
/// </summary>
internal static class HealthSums
{
    /// <summary>
    /// How many months runway's spending is averaged over, the month and the ones before it.
    /// </summary>
    public const int RunwayMonths = 3;

    /// <summary>
    /// What each month's transactions add up to.
    /// </summary>
    /// <param name="transactions">The transactions, transfers included.</param>
    /// <param name="links">The savings accounts, bill payments and debt payments.</param>
    /// <param name="groups">The groups of the tags in view, by tag id.</param>
    /// <param name="intoGoals">What each transaction puts into goals tracking tags, by id.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static Dictionary<PayPeriod, HealthMonthSums> ByPeriod(IEnumerable<ITransactionFacts> transactions,
        HealthLinks links, IReadOnlyDictionary<Guid, TagGroup> groups, IReadOnlyDictionary<Guid, decimal> intoGoals,
        PayCalendar calendar, TimeZoneInfo timeZone)
    {
        Dictionary<PayPeriod, HealthMonthSums> byPeriod = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            PayPeriod period = calendar.Containing(transaction.OccurredAt.LocalDayIn(timeZone));

            if (!byPeriod.TryGetValue(period, out HealthMonthSums? sums))
            {
                sums = new HealthMonthSums();
                byPeriod[period] = sums;
            }

            Add(sums, transaction, links, groups, intoGoals);
        }

        return byPeriod;
    }

    /// <summary>
    /// Each month's figures, oldest first.
    /// </summary>
    /// <param name="periods">The months, oldest first.</param>
    /// <param name="sums">What each month's transactions add up to.</param>
    /// <param name="easyAccess">What could be got at at each month's end.</param>
    /// <param name="byNeeds">Whether runway goes by needs, or else by all spending.</param>
    /// <param name="householdIncome">The household's monthly income, 0 when no one's is known. A month's rates are
    /// of this when it's more than the month's money in.</param>
    public static List<HealthMonth> Months(IReadOnlyList<PayPeriod> periods,
        IReadOnlyDictionary<PayPeriod, HealthMonthSums> sums, IReadOnlyDictionary<PayPeriod, decimal> easyAccess,
        bool byNeeds, decimal householdIncome = 0m)
    {
        List<HealthMonth> months = [];

        for (int index = 0; index < periods.Count; index++)
        {
            PayPeriod period = periods[index];
            HealthMonthSums month = SumsOf(sums, period);
            decimal average = SpendingAverage(periods, sums, index, byNeeds);
            decimal flexible = month.Spent - month.Fixed;
            decimal balance = easyAccess.GetValueOrDefault(period);
            decimal income = Math.Max(month.MoneyIn, householdIncome);

            months.Add(new HealthMonth
            {
                Year = period.Year,
                MonthNumber = period.Month,
                Start = period.Start,
                End = period.End,
                MoneyIn = month.MoneyIn,
                Income = income,
                Saved = month.Saved,
                SavingsRate = Percent(month.Saved, income),
                EasyAccess = balance,
                SpendingAverage = average,
                Runway = Runway(balance, average),
                Fixed = month.Fixed,
                Flexible = flexible,
                FixedShare = Percent(month.Fixed, month.Spent),
                DebtPaid = month.DebtPaid,
                DebtToIncome = Percent(month.DebtPaid, income),
                BillsToIncome = Percent(month.Fixed, income)
            });
        }

        return months;
    }

    /// <summary>
    /// How many months <paramref name="balance"/> lasts at <paramref name="monthly"/>, to one decimal place. Null
    /// when nothing is spent.
    /// </summary>
    /// <param name="balance">The money that could be got at.</param>
    /// <param name="monthly">What's spent a month.</param>
    public static decimal? Runway(decimal balance, decimal monthly)
    {
        if (monthly <= 0)
        {
            return null;
        }

        return Math.Round(Math.Max(0m, balance) / monthly, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// <paramref name="part"/> as a whole percentage of <paramref name="whole"/>, null when the whole is nothing.
    /// </summary>
    public static int? Percent(decimal part, decimal whole)
    {
        if (whole <= 0)
        {
            return null;
        }

        return (int)Math.Round(part / whole * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Adds <paramref name="transaction"/> to its month.
    /// </summary>
    private static void Add(HealthMonthSums sums, ITransactionFacts transaction, HealthLinks links,
        IReadOnlyDictionary<Guid, TagGroup> groups, IReadOnlyDictionary<Guid, decimal> intoGoals)
    {
        sums.HasTransactions = true;

        if (transaction.CountsAsIncomeOrSpending)
        {
            AddIncomeOrSpending(sums, transaction, links);
        }

        foreach (GroupedAmount part in TagGroupSums.Of(transaction, groups))
        {
            if (part.Group == TagGroup.Need)
            {
                sums.Needs += part.Amount;
            }
        }

        if (links.DebtPaymentIds.Contains(transaction.Id) && decimal.IsNegative(transaction.Amount))
        {
            sums.DebtPaid -= transaction.Amount;
        }

        sums.Saved += SavedAmounts.IntoSavingsAccounts(transaction, links.SavingsAccountIds);
        sums.Saved += intoGoals.GetValueOrDefault(transaction.Id);
    }

    /// <summary>
    /// Adds money in, or spending and whether it paid a bill.
    /// </summary>
    private static void AddIncomeOrSpending(HealthMonthSums sums, ITransactionFacts transaction, HealthLinks links)
    {
        if (!decimal.IsNegative(transaction.Amount))
        {
            sums.MoneyIn += transaction.Amount;

            return;
        }

        sums.Spent -= transaction.Amount;

        if (links.BillPaymentIds.Contains(transaction.Id))
        {
            sums.Fixed -= transaction.Amount;
        }
    }

    /// <summary>
    /// The average of needs, or of all spending, over the month at <paramref name="index"/> and up to 2 before it.
    /// </summary>
    private static decimal SpendingAverage(IReadOnlyList<PayPeriod> periods,
        IReadOnlyDictionary<PayPeriod, HealthMonthSums> sums, int index, bool byNeeds)
    {
        List<decimal> spent = [];

        for (int back = 0; back < RunwayMonths && index - back >= 0; back++)
        {
            HealthMonthSums month = SumsOf(sums, periods[index - back]);
            spent.Add(byNeeds ? month.NeedsSpent : month.Spent);
        }

        return Math.Round(spent.Average(), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// A month's sums, none when nothing happened in it.
    /// </summary>
    private static HealthMonthSums SumsOf(IReadOnlyDictionary<PayPeriod, HealthMonthSums> sums, PayPeriod period) =>
        sums.GetValueOrDefault(period) ?? new HealthMonthSums();
}
