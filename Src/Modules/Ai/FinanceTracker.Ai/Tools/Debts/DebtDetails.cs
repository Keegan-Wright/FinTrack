namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// More about one debt.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="StartingBalance">What was owed when it started.</param>
/// <param name="StartedOn">The day it started.</param>
/// <param name="PaidSoFar">What's been paid since.</param>
/// <param name="Payments">Its payments, newest first, at most <see cref="DebtTools.MostPayments"/>.</param>
/// <param name="MorePaymentsThanShown">Whether there were more than shown.</param>
/// <param name="History">What it owed at its start, each month end and today, oldest first, at most the last
/// <see cref="DebtTools.MostMonths"/>.</param>
/// <param name="AtAnotherPayment">What paying another amount a month would do, null when none was asked for.</param>
public sealed record DebtDetails(string Name, decimal StartingBalance, DateOnly StartedOn, decimal PaidSoFar,
    List<DebtPaymentFound> Payments, bool MorePaymentsThanShown, List<DebtOwed> History,
    DebtAtPayment? AtAnotherPayment);
