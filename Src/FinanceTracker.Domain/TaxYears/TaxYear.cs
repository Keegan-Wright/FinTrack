namespace FinanceTracker.Domain.TaxYears;

/// <summary>
/// A UK tax year, from 6 April to 5 April the year after.
/// </summary>
/// <param name="StartYear">The year it starts in, e.g. 2026 for 6 April 2026 to 5 April 2027.</param>
public readonly record struct TaxYear(int StartYear)
{
    /// <summary>
    /// The month a tax year starts in.
    /// </summary>
    public const int StartMonth = 4;

    /// <summary>
    /// The day of <see cref="StartMonth"/> a tax year starts on.
    /// </summary>
    public const int StartDay = 6;

    /// <summary>
    /// Its first day, 6 April.
    /// </summary>
    public DateOnly Start => new(StartYear, StartMonth, StartDay);

    /// <summary>
    /// Its last day, 5 April the year after.
    /// </summary>
    public DateOnly End => new(StartYear + 1, StartMonth, StartDay - 1);

    /// <summary>
    /// The tax year before it.
    /// </summary>
    public TaxYear Previous => new(StartYear - 1);

    /// <summary>
    /// The tax year <paramref name="day"/> is in.
    /// </summary>
    /// <param name="day">The day.</param>
    public static TaxYear Containing(DateOnly day)
    {
        TaxYear startingThisYear = new(day.Year);

        if (day >= startingThisYear.Start)
        {
            return startingThisYear;
        }

        return startingThisYear.Previous;
    }

    /// <summary>
    /// Whether <paramref name="day"/> is in it.
    /// </summary>
    /// <param name="day">The day.</param>
    public bool Contains(DateOnly day) => day >= Start && day <= End;
}
