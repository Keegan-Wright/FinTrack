namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Money spent at a place, for the Places report, see <see cref="PlaceSums"/>.
/// </summary>
/// <param name="Description">The bank's description, which names the place.</param>
/// <param name="Day">The day it was spent, where the user is.</param>
/// <param name="Spent">How much, more than 0.</param>
internal sealed record PlaceSpend(string Description, DateOnly Day, decimal Spent);
