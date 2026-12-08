namespace FinanceTracker.Ai.Tools.MoneyOwed;

/// <summary>
/// Money the user expects back for a payment.
/// </summary>
/// <param name="Payment">What the bank called the payment.</param>
/// <param name="PaidOn">The day it was paid.</param>
/// <param name="Paid">What was paid.</param>
/// <param name="Expected">How much is expected back.</param>
/// <param name="From">Who it's expected from, null when the user didn't say.</param>
/// <param name="DueOn">The day it should be back by.</param>
/// <param name="IsLate">Whether it's still to come after the day it was due.</param>
/// <param name="BackOn">The day it came back, null while it's still to come.</param>
/// <param name="BackAs">What the bank called the money in that brought it back, null when there's none.</param>
/// <param name="TickedOff">Whether the user ticked it off themselves, rather than FinTrack seeing it come in.</param>
public sealed record OwedFound(string Payment, DateOnly PaidOn, decimal Paid, decimal Expected, string? From,
    DateOnly DueOn, bool IsLate, DateOnly? BackOn, string? BackAs, bool TickedOff);
