using FinanceTracker.Domain.Bills;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// One change tried in a what if, made to a copy of what the forecast works from, never to anything real.
/// </summary>
/// <param name="Kind">What it tries.</param>
/// <param name="TargetId">The bill, standing order, direct debit, savings goal or debt it's for, null for other
/// kinds.</param>
/// <param name="Amount">The new pay for <see cref="ScenarioChangeKind.ChangePay"/>, the amount more each month for a
/// goal or debt, what's spent for <see cref="ScenarioChangeKind.OneOffSpend"/>, each payment of a new bill, or what's
/// borrowed for <see cref="ScenarioChangeKind.TakeLoan"/>. Nothing for <see cref="ScenarioChangeKind.CancelBill"/>.
/// </param>
/// <param name="On">The day pay changes from, the one-off spend is, a new bill is first paid or a loan arrives, null
/// for other kinds.</param>
/// <param name="Name">What a one-off spend is, or the name of the bill, goal or debt chosen, kept so a change whose one
/// has gone can still say what it was.</param>
/// <param name="Frequency">How often a new bill is paid, null for other kinds.</param>
/// <param name="Repayment">What a loan repays each month, null for other kinds.</param>
/// <param name="Months">How many months a loan is repaid over, null for other kinds.</param>
/// <param name="Deposit">What a loan's deposit costs on the day it's taken out, out of the spending account, null for
/// none.</param>
/// <param name="ArrivesInAccount">Whether what a loan borrows arrives in the spending account, as a personal loan does,
/// rather than going straight to the seller, as car finance does. Null for other kinds.</param>
public sealed record ScenarioChange(
    ScenarioChangeKind Kind,
    Guid? TargetId,
    decimal Amount,
    DateOnly? On,
    string? Name,
    BillFrequency? Frequency = null,
    decimal? Repayment = null,
    int? Months = null,
    decimal? Deposit = null,
    bool? ArrivesInAccount = null);
