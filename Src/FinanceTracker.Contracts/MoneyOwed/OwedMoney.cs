using System.ComponentModel;

namespace FinanceTracker.Contracts.MoneyOwed;

/// <summary>
/// Money the user expects back for a payment, e.g. a refund or a friend paying their share.
/// </summary>
public class OwedMoney
{
    /// <summary>
    /// Which it is.
    /// </summary>
    [Description("Which it is")]
    public Guid Id { get; init; }

    /// <summary>
    /// The payment it's for.
    /// </summary>
    [Description("The payment it's for")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// What the bank called the payment.
    /// </summary>
    [Description("What the bank called the payment")]
    public required string Description { get; init; }

    /// <summary>
    /// The day it was paid.
    /// </summary>
    [Description("The day it was paid")]
    public DateOnly PaidOn { get; init; }

    /// <summary>
    /// What was paid, more than 0.
    /// </summary>
    [Description("What was paid, more than 0")]
    public decimal Paid { get; init; }

    /// <summary>
    /// How much is expected back, more than 0.
    /// </summary>
    [Description("How much is expected back, more than 0")]
    public decimal Amount { get; init; }

    /// <summary>
    /// Who it's expected from, null when not said.
    /// </summary>
    [Description("Who it's expected from, empty when not said")]
    public string? From { get; init; }

    /// <summary>
    /// The day it should be back by.
    /// </summary>
    [Description("The day it should be back by")]
    public DateOnly DueOn { get; init; }

    /// <summary>
    /// The day it came back, null while it's still to come.
    /// </summary>
    [Description("The day it came back, empty while still to come")]
    public DateOnly? BackOn { get; init; }

    /// <summary>
    /// The money in that brought it back, null while it's still to come or when it came another way.
    /// </summary>
    [Description("The money in that brought it back, empty while still to come or when it came another way")]
    public Guid? BackTransactionId { get; init; }

    /// <summary>
    /// What the bank called the money in that brought it back, null when there's none or it's no longer there.
    /// </summary>
    [Description("What the bank called the money in that brought it back")]
    public string? BackDescription { get; init; }

    /// <summary>
    /// Whether the user ticked it off themselves, rather than FinTrack seeing it come in.
    /// </summary>
    [Description("Whether the user ticked it off themselves")]
    public bool TickedOff { get; init; }

    /// <summary>
    /// Whether it's still to come after <see cref="DueOn"/>.
    /// </summary>
    [Description("Whether it's still to come after the day it was due back")]
    public bool IsLate { get; init; }
}
