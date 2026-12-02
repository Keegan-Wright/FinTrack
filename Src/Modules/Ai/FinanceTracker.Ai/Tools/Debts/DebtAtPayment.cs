namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// When a debt would be paid off paying a set amount a month from today.
/// </summary>
/// <param name="MonthlyPayment">The amount a month.</param>
/// <param name="PaidOffOn">When it would be paid off, null when the amount doesn't cover the interest.</param>
/// <param name="MonthsLeft">How many payments it would take, null when it never would.</param>
/// <param name="InterestLeft">The interest there would be to pay, null when it never would.</param>
public sealed record DebtAtPayment(decimal MonthlyPayment, DateOnly? PaidOffOn, int? MonthsLeft,
    decimal? InterestLeft);
