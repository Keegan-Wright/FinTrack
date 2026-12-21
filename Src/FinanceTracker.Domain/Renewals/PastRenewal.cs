namespace FinanceTracker.Domain.Renewals;

/// <summary>
/// A time a renewal was renewed, kept when it moves on to its next date.
/// </summary>
/// <param name="Due">The date it was due.</param>
/// <param name="RenewedOn">The day the user said it was renewed.</param>
public sealed record PastRenewal(DateOnly Due, DateOnly RenewedOn);
