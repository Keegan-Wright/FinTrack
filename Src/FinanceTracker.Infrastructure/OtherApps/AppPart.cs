namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// One part of a split transaction.
/// </summary>
/// <param name="Amount">The part's amount, signed like the transaction.</param>
/// <param name="Tag">Its category or tag, null for none.</param>
/// <param name="Note">Its note, null for none.</param>
internal sealed record AppPart(decimal Amount, string? Tag, string? Note);
