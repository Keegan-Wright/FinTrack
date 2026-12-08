namespace FinanceTracker.Infrastructure.Common.UnusualActivity;

/// <summary>
/// A payment worth a second look, found the same way as the unusual activity notifications.
/// </summary>
public sealed record UnusualPayment
{
    /// <summary>
    /// Why it's worth a look.
    /// </summary>
    public required UnusualPaymentKind Kind { get; init; }

    /// <summary>
    /// The account it's on.
    /// </summary>
    public required Guid AccountId { get; init; }

    /// <summary>
    /// What the bank called it.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// What was paid, more than 0.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    /// The day it was paid, where the user is.
    /// </summary>
    public required DateOnly PaidOn { get; init; }

    /// <summary>
    /// The day the payment it may duplicate was paid, null for other kinds.
    /// </summary>
    public DateOnly? AlsoPaidOn { get; init; }

    /// <summary>
    /// The ended bill it pays, null for other kinds.
    /// </summary>
    public string? BillName { get; init; }

    /// <summary>
    /// The day the user ended the bill, null for other kinds.
    /// </summary>
    public DateOnly? BillEndedOn { get; init; }
}
