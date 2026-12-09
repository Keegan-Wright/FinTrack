namespace FinanceTracker.Ai.Tools.SettleUp;

/// <summary>
/// One thing that changed what's owed.
/// </summary>
/// <param name="What">What happened, e.g. <c>you shared a payment</c> or <c>they paid you</c>.</param>
/// <param name="Amount">How much.</param>
/// <param name="On">The day.</param>
/// <param name="Payment">What the bank called the payment shared, null for a settlement.</param>
/// <param name="Note">The note on it, null for none.</param>
public sealed record SettleUpEntryFound(string What, decimal Amount, DateOnly On, string? Payment, string? Note);
