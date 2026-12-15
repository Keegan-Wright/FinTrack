namespace FinanceTracker.Ai.Tools.Health;

/// <summary>
/// A month's health figures. Amounts spent and paid are positive. A share is null when there was nothing to take it
/// of.
/// </summary>
/// <param name="Month">The month, as yyyy-MM.</param>
/// <param name="From">Its first day, a payday when months run from pay to pay.</param>
/// <param name="To">Its last day.</param>
/// <param name="MoneyIn">Money in, moves between the user's own accounts left out.</param>
/// <param name="Income">What the rates are of. Money in, or the household's monthly income when that's more, as
/// pay can go into accounts the user doesn't see.</param>
/// <param name="Saved">Moved into savings less taken back out, below 0 when more came out.</param>
/// <param name="SavingsRate">Saved as a percentage of income.</param>
/// <param name="EasyAccess">What could be got at by the month's end, every account that isn't a card.</param>
/// <param name="SpendingAverage">The average spent on needs, or on everything when no tags are grouped, over the
/// month and the 2 before.</param>
/// <param name="RunwayMonths">How many months the easy access money would last at that average.</param>
/// <param name="Fixed">Spent on bills.</param>
/// <param name="Flexible">All other spending.</param>
/// <param name="FixedShare">Bills as a percentage of all spending.</param>
/// <param name="DebtPaid">Paid towards debts.</param>
/// <param name="DebtToIncome">Debt paid as a percentage of income.</param>
/// <param name="BillsToIncome">Bills as a percentage of income.</param>
public sealed record HealthMonthFound(string Month, DateOnly From, DateOnly To, decimal MoneyIn, decimal Income,
    decimal Saved, int? SavingsRate, decimal EasyAccess, decimal SpendingAverage, decimal? RunwayMonths,
    decimal Fixed, decimal Flexible, int? FixedShare, decimal DebtPaid, int? DebtToIncome, int? BillsToIncome);
