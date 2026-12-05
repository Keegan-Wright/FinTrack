namespace FinanceTracker.Domain.Reviews;

/// <summary>
/// The year a year in review covers, the calendar year or the UK tax year from 6 April.
/// </summary>
/// <param name="Start">Its first day.</param>
/// <param name="End">Its last day.</param>
/// <param name="IsTaxYear">Whether it's a tax year.</param>
public sealed record ReviewYear(DateOnly Start, DateOnly End, bool IsTaxYear)
{
    /// <summary>
    /// The month a tax year starts in.
    /// </summary>
    public const int TaxYearMonth = 4;

    /// <summary>
    /// The day of <see cref="TaxYearMonth"/> a tax year starts on.
    /// </summary>
    public const int TaxYearDay = 6;

    /// <summary>
    /// The calendar year or tax year starting in <paramref name="year"/>.
    /// </summary>
    /// <param name="year">The year it starts in.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static ReviewYear Starting(int year, bool taxYear)
    {
        if (!taxYear)
        {
            return new ReviewYear(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), IsTaxYear: false);
        }

        DateOnly start = new(year, TaxYearMonth, TaxYearDay);
        return new ReviewYear(start, start.AddYears(1).AddDays(-1), IsTaxYear: true);
    }

    /// <summary>
    /// The last year to have ended before <paramref name="today"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static ReviewYear LastEnded(DateOnly today, bool taxYear)
    {
        ReviewYear current = Containing(today, taxYear);
        return Starting(current.Start.Year - 1, taxYear);
    }

    /// <summary>
    /// The year <paramref name="day"/> is in.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static ReviewYear Containing(DateOnly day, bool taxYear)
    {
        ReviewYear starting = Starting(day.Year, taxYear);
        if (day < starting.Start)
        {
            return Starting(day.Year - 1, taxYear);
        }

        return starting;
    }

    /// <summary>
    /// Whether <paramref name="day"/> is in it.
    /// </summary>
    /// <param name="day">The day.</param>
    public bool Contains(DateOnly day) => day >= Start && day <= End;
}
