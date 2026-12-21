namespace FinanceTracker.Contracts.Renewals;

/// <summary>
/// Says a renewal was renewed, moving it on to its next date.
/// </summary>
public class RenewRenewal
{
    /// <summary>
    /// The day it was renewed.
    /// </summary>
    public DateOnly RenewedOn { get; set; }
}
