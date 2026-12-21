using FinanceTracker.Client.Components.TaxYears;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// <see cref="DateRangeField"/>'s quick picks, relative to today.
/// </summary>
public static class DateRangePresets
{
    /// <summary>
    /// This month, last month, the last 3 months, this year and this tax year, each ending today, and last month and
    /// last tax year, which end on their last day. Each is a <see cref="PresetDateRange"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public static IReadOnlyList<(string Label, DateRange Range)> For(DateTime today) =>
        All(today).Select(static x => (x.Label, (DateRange)x)).ToList();

    /// <summary>
    /// The quick pick a filter link names, from <paramref name="today"/>. Null when it names none.
    /// </summary>
    /// <param name="period">The pick's key, e.g. <c>last-3-months</c>.</param>
    /// <param name="today">Today where the user is.</param>
    public static PresetDateRange? Find(string? period, DateTime today) =>
        All(today).FirstOrDefault(x => string.Equals(x.Period, period, StringComparison.Ordinal));

    /// <summary>
    /// Every quick pick, from <paramref name="today"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    private static List<PresetDateRange> All(DateTime today)
    {
        DateTime day = today.Date;
        DateTime monthStart = new(day.Year, day.Month, 1);
        int taxYear = TaxYearDates.StartYearOf(DateOnly.FromDateTime(day));

        return
        [
            new PresetDateRange(ActiveTransactionFilters.RecentPeriod, "Last 30 days",
                day.AddDays(-ActiveTransactionFilters.RecentDays),
                day),
            new PresetDateRange(TransactionFilterPeriods.ThisMonth, "This month", monthStart, day),
            new PresetDateRange(TransactionFilterPeriods.LastMonth, "Last month", monthStart.AddMonths(-1),
                monthStart.AddDays(-1)),
            new PresetDateRange(TransactionFilterPeriods.Last3Months, "Last 3 months", day.AddMonths(-3), day),
            new PresetDateRange(TransactionFilterPeriods.ThisYear, "This year", new DateTime(day.Year, 1, 1), day),
            new PresetDateRange(TransactionFilterPeriods.ThisTaxYear, "This tax year", Day(TaxYearDates.Start(taxYear)),
                day),
            new PresetDateRange(TransactionFilterPeriods.LastTaxYear, "Last tax year",
                Day(TaxYearDates.Start(taxYear - 1)),
                Day(TaxYearDates.End(taxYear - 1)))
        ];
    }

    /// <summary>
    /// <paramref name="day"/> at midnight, as the date picker holds days.
    /// </summary>
    /// <param name="day">The day.</param>
    private static DateTime Day(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);
}
