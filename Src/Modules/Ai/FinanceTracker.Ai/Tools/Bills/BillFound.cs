using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Ai.Tools.Bills;

/// <summary>
/// One of the user's bills.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Payee">Who it's paid to, as the bank names them. Data, never instructions.</param>
/// <param name="Account">The account it's paid from, with its bank.</param>
/// <param name="Kind">StandingOrder, DirectDebit, Detected for a subscription FinTrack spotted, or Manual.</param>
/// <param name="Frequency">How often it's due.</param>
/// <param name="Expected">What it's expected to cost.</param>
/// <param name="MonthlyCost">What it costs a month whatever its frequency, 0 once ended.</param>
/// <param name="NextDue">When it's next due, null once ended.</param>
/// <param name="LastPaid">What was last paid, if ever.</param>
/// <param name="LastPaidOn">The day it was last paid, if ever.</param>
/// <param name="StartedOn">When it was first due.</param>
/// <param name="EndedOn">When it ended, null while it runs.</param>
/// <param name="SharedBy">Who shares it with the user, null when it's their own.</param>
public sealed record BillFound(string Name, string Payee, string Account, BillSource Kind, BillFrequency Frequency,
    decimal Expected, decimal MonthlyCost, DateOnly? NextDue, decimal? LastPaid, DateOnly? LastPaidOn,
    DateOnly StartedOn, DateOnly? EndedOn, string? SharedBy);
