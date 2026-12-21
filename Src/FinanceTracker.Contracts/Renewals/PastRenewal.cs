namespace FinanceTracker.Contracts.Renewals;

/// <summary>
/// A time a renewal was renewed.
/// </summary>
public class PastRenewal
{
    /// <summary>
    /// The date it was due.
    /// </summary>
    public DateOnly Due { get; init; }

    /// <summary>
    /// The day the user said it was renewed.
    /// </summary>
    public DateOnly RenewedOn { get; init; }
}
