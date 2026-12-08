using FinanceTracker.Infrastructure.Common.UnusualActivity;

namespace FinanceTracker.Ai.Tools.UnusualActivity;

/// <summary>
/// A payment worth a second look.
/// </summary>
/// <param name="Kind">Why it's worth a look.</param>
/// <param name="Payment">What the bank called it.</param>
/// <param name="Amount">What was paid.</param>
/// <param name="PaidOn">The day it was paid.</param>
/// <param name="Account">The account it's on, null when it isn't known.</param>
/// <param name="AlsoPaidOn">The day of the payment it may duplicate, null for other kinds.</param>
/// <param name="Bill">The ended bill it pays, null for other kinds.</param>
/// <param name="BillEndedOn">The day the user ended the bill, null for other kinds.</param>
/// <param name="Link">The transactions page on the day, searching for it.</param>
public sealed record UnusualFound(UnusualPaymentKind Kind, string Payment, decimal Amount, DateOnly PaidOn,
    string? Account, DateOnly? AlsoPaidOn, string? Bill, DateOnly? BillEndedOn, string Link);
