using FinanceTracker.Contracts.Health;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Reviews;

namespace FinanceTracker.Infrastructure.Health;

/// <summary>
/// Short plain notes when a health figure crosses a fixed line. They say what's so, never what to do. The lines are
/// listed in the spending insights docs, keep the two in step.
/// </summary>
internal static class HealthPointers
{
    /// <summary>
    /// Runway under this many months is pointed out.
    /// </summary>
    public const decimal RunwayUnder = 3m;

    /// <summary>
    /// A savings rate under this percentage is pointed out.
    /// </summary>
    public const int SavingsRateUnder = 10;

    /// <summary>
    /// Debt payments over this percentage of money in are pointed out.
    /// </summary>
    public const int DebtToIncomeOver = 36;

    /// <summary>
    /// Bills over this percentage of spending are pointed out, only in a month with no money in to set them against.
    /// </summary>
    public const int FixedShareOver = 60;

    /// <summary>
    /// Bills over this percentage of income are pointed out.
    /// </summary>
    public const int BillsToIncomeOver = 50;

    /// <summary>
    /// How many months in a row something has to keep up to be pointed out.
    /// </summary>
    public const int MonthsRunning = 3;

    /// <summary>
    /// The least a category has to be above its average each month, in money.
    /// </summary>
    public const decimal CategoryAboveBy = 20m;

    /// <summary>
    /// The least a category has to be above its average each month, as a percentage of it.
    /// </summary>
    public const int CategoryAbovePercent = 25;

    /// <summary>
    /// The most categories pointed out, the furthest above first.
    /// </summary>
    public const int MaxCategories = 3;

    /// <summary>
    /// The pointers for the last of <paramref name="months"/>.
    /// </summary>
    /// <param name="months">Each month's figures, oldest first, including those before the ones shown.</param>
    /// <param name="runwayNow">Today's runway, null when nothing was spent.</param>
    /// <param name="periods">The months, in the same order.</param>
    /// <param name="spending">Each month's spending by category.</param>
    public static List<string> For(IReadOnlyList<HealthMonth> months, decimal? runwayNow,
        IReadOnlyList<PayPeriod> periods, IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending)
    {
        List<string> pointers = [];

        if (months.Count == 0)
        {
            return pointers;
        }

        HealthMonth last = months[^1];

        if (runwayNow < RunwayUnder)
        {
            pointers.Add($"Runway under {RunwayUnder} months");
        }

        if (last.SavingsRate < SavingsRateUnder)
        {
            pointers.Add($"Saving under {SavingsRateUnder}% of income");
        }
        else if (SavingLessThanUsual(months))
        {
            pointers.Add($"Saving less than usual {MonthsRunning} months running");
        }

        if (last.DebtToIncome > DebtToIncomeOver)
        {
            pointers.Add($"Debt payments over {DebtToIncomeOver}% of income");
        }

        if (last.BillsToIncome > BillsToIncomeOver)
        {
            pointers.Add($"Bills over {BillsToIncomeOver}% of income");
        }
        else if (last.BillsToIncome is null && last.FixedShare > FixedShareOver)
        {
            pointers.Add($"Bills over {FixedShareOver}% of spending");
        }

        pointers.AddRange(CategoriesAboveAverage(periods, spending)
            .Select(static x => $"{x} above its average {MonthsRunning} months running"));

        return pointers;
    }

    /// <summary>
    /// Whether the savings rate was below its average over the 6 months before, each of the last 3 months.
    /// </summary>
    private static bool SavingLessThanUsual(IReadOnlyList<HealthMonth> months)
    {
        if (months.Count <= MonthsRunning)
        {
            return false;
        }

        for (int index = months.Count - MonthsRunning; index < months.Count; index++)
        {
            List<int> earlier = months
                .Take(index)
                .TakeLast(CategoryTrends.EarlierPeriods)
                .Select(static x => x.SavingsRate)
                .OfType<int>()
                .ToList();

            if (months[index].SavingsRate is not { } rate || earlier.Count == 0 || rate >= earlier.Average())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The categories well above their average each of the last 3 months, the furthest above first.
    /// </summary>
    private static IEnumerable<string> CategoriesAboveAverage(IReadOnlyList<PayPeriod> periods,
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending)
    {
        if (periods.Count <= MonthsRunning)
        {
            return [];
        }

        // Those well above in the first of the months, then only those still well above in each after it
        int first = periods.Count - MonthsRunning;
        Dictionary<string, decimal> lastChanges = WellAbove(periods, spending, first);
        HashSet<string> running = [.. lastChanges.Keys];

        for (int index = first + 1; index < periods.Count; index++)
        {
            lastChanges = WellAbove(periods, spending, index);
            running.IntersectWith(lastChanges.Keys);
        }

        return running
            .OrderByDescending(x => lastChanges[x])
            .ThenBy(static x => x, StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxCategories);
    }

    /// <summary>
    /// The categories well above their average in the month at <paramref name="index"/>, with how far above.
    /// </summary>
    private static Dictionary<string, decimal> WellAbove(IReadOnlyList<PayPeriod> periods,
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending, int index)
    {
        List<IReadOnlyDictionary<string, decimal>> earlier = [];

        for (int back = 1; back <= CategoryTrends.EarlierPeriods && index - back >= 0; back++)
        {
            earlier.Add(SpentIn(spending, periods[index - back]));
        }

        return CategoryTrends.From(SpentIn(spending, periods[index]), earlier)
            .Where(static x => x.Average > 0 && x.Change >= CategoryAboveBy && x.ChangePercent >= CategoryAbovePercent)
            .ToDictionary(static x => x.Category, static x => x.Change);
    }

    /// <summary>
    /// A month's spending by category, none when nothing was spent.
    /// </summary>
    private static Dictionary<string, decimal> SpentIn(
        IReadOnlyDictionary<PayPeriod, Dictionary<string, decimal>> spending, PayPeriod period)
    {
        if (spending.TryGetValue(period, out Dictionary<string, decimal>? spent))
        {
            return spent;
        }

        return [];
    }
}
