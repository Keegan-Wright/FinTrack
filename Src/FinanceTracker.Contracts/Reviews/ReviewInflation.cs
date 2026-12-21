namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// How what the user pays changed over a year in review, against the year before it.
/// </summary>
public class ReviewInflation
{
    /// <summary>
    /// How much more the bills paid in both years cost, as a percentage. Null when there are none.
    /// </summary>
    public decimal? BillsPercent { get; init; }

    /// <summary>
    /// How much more a visit to the places visited in both years cost, as a percentage. Null when there are none.
    /// </summary>
    public decimal? PlacesPercent { get; init; }
}
