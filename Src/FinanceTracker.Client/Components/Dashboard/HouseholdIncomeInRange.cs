namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// The household's income for the range the dashboard shows, from what its members take home a month, so it can be
/// set against the same range's money out. A month's range is a month's income, the other ranges their share of a
/// year of it by days.
/// </summary>
/// <param name="Amount">The income for the range.</param>
/// <param name="Period">How the range reads after the amount, e.g. <c>a month</c>.</param>
/// <param name="IsJustYou">Whether it's only the user's own income, as they chose Just me.</param>
/// <remarks>
/// A record, so <see cref="DashboardData"/> carries it from the prerender to the browser as JSON.
/// </remarks>
public sealed record HouseholdIncomeInRange(decimal Amount, string Period, bool IsJustYou)
{
    /// <summary>
    /// Months in a year.
    /// </summary>
    private const int MonthsInAYear = 12;

    /// <summary>
    /// The days the last days preset covers.
    /// </summary>
    private const int LastDays = 30;

    /// <summary>
    /// The share of <paramref name="monthlyIncome"/> for <paramref name="preset"/>, the range running to
    /// <paramref name="today"/>.
    /// </summary>
    /// <param name="monthlyIncome">The household's monthly income.</param>
    /// <param name="isJustYou">Whether it's only the user's own income.</param>
    /// <param name="preset">The range chosen.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns><see langword="null"/> when the household has no income given.</returns>
    public static HouseholdIncomeInRange? For(decimal monthlyIncome, bool isJustYou, DashboardRangePreset preset,
        DateOnly today)
    {
        if (monthlyIncome <= 0)
        {
            return null;
        }

        decimal yearly = monthlyIncome * MonthsInAYear;

        if (preset == DashboardRangePreset.Last30Days)
        {
            return new HouseholdIncomeInRange(yearly * LastDays / DaysIn(today.Year), $"over {LastDays} days",
                isJustYou);
        }

        if (preset == DashboardRangePreset.ThisYear)
        {
            return new HouseholdIncomeInRange(yearly * today.DayOfYear / DaysIn(today.Year), "so far this year",
                isJustYou);
        }

        // This month, a calendar month or a pay period, is a month's pay whatever its length
        return new HouseholdIncomeInRange(monthlyIncome, "a month", isJustYou);
    }

    /// <summary>
    /// The days in <paramref name="year"/>.
    /// </summary>
    /// <param name="year">The year.</param>
    private static int DaysIn(int year) => DateTime.IsLeapYear(year) ? 366 : 365;
}
