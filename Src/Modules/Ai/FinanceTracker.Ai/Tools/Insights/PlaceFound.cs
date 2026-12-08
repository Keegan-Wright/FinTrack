namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A place the user spent at.
/// </summary>
/// <param name="Name">The place, as FinTrack or the user names it.</param>
/// <param name="Visits">How many payments there.</param>
/// <param name="Spent">What was spent there.</param>
/// <param name="AVisit">What was spent a visit, on average.</param>
/// <param name="LastVisit">The last day the user spent there.</param>
public sealed record PlaceFound(string Name, int Visits, decimal Spent, decimal AVisit, DateOnly LastVisit);
