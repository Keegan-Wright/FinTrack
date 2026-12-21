namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A place visited often enough in both periods, with the average a visit in each.
/// </summary>
/// <param name="Name">The place, as the user calls it.</param>
/// <param name="AVisitBefore">The average a visit a year earlier.</param>
/// <param name="AVisitNow">The average a visit in the dates looked at.</param>
/// <param name="ChangePercent">The change as a percentage of before.</param>
/// <param name="VisitsBefore">How many visits a year earlier.</param>
/// <param name="VisitsNow">How many visits in the dates looked at.</param>
public sealed record PlacePriceFound(string Name, decimal AVisitBefore, decimal AVisitNow, decimal? ChangePercent,
    int VisitsBefore, int VisitsNow);
