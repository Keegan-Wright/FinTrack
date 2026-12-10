namespace FinanceTracker.Client.Components.TaxYears;

/// <summary>
/// The days of a UK tax year, from 6 April to 5 April the year after.
/// </summary>
public static class TaxYearDates
{
    /// <summary>
    /// The month a tax year starts in.
    /// </summary>
    private const int StartMonth = 4;

    /// <summary>
    /// The day of <see cref="StartMonth"/> a tax year starts on.
    /// </summary>
    private const int StartDay = 6;

    /// <summary>
    /// The year the tax year <paramref name="day"/> is in starts in.
    /// </summary>
    /// <param name="day">The day.</param>
    public static int StartYearOf(DateOnly day)
    {
        if (day < Start(day.Year))
        {
            return day.Year - 1;
        }

        return day.Year;
    }

    /// <summary>
    /// The first day of the tax year starting in <paramref name="startYear"/>, 6 April.
    /// </summary>
    /// <param name="startYear">The year it starts in.</param>
    public static DateOnly Start(int startYear) => new(startYear, StartMonth, StartDay);

    /// <summary>
    /// The last day of the tax year starting in <paramref name="startYear"/>, 5 April the year after.
    /// </summary>
    /// <param name="startYear">The year it starts in.</param>
    public static DateOnly End(int startYear) => Start(startYear + 1).AddDays(-1);
}
