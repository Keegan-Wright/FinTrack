namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Money spent, with the place the bank names, what the user calls it, and the month it's in, see
/// <see cref="PlaceSums"/>.
/// </summary>
/// <param name="BankName">The place's name from the bank's description.</param>
/// <param name="Name">What the user calls it.</param>
/// <param name="Month">Which of the report's months it's in.</param>
/// <param name="Spend">What was spent.</param>
internal sealed record PlacedSpend(string BankName, string Name, int Month, PlaceSpend Spend);
