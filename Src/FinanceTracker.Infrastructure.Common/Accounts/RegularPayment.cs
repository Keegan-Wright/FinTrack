namespace FinanceTracker.Infrastructure.Common.Accounts;

/// <summary>
/// A standing order or direct debit on an account, as of when the bank last released them. Banks only do so just after
/// the user connects or renews.
/// </summary>
public sealed record RegularPayment
{
    /// <summary>
    /// The account it's on.
    /// </summary>
    public required Guid AccountId { get; init; }

    /// <summary>
    /// Whether it's a standing order or a direct debit.
    /// </summary>
    public required RegularPaymentKind Kind { get; init; }

    /// <summary>
    /// Who it pays, as the bank names them.
    /// </summary>
    public required string Payee { get; init; }

    /// <summary>
    /// The bank's status for it, e.g. active.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// How often it pays, e.g. Monthly. Null for a direct debit, or when it isn't recognised.
    /// </summary>
    public string? Frequency { get; init; }

    /// <summary>
    /// The currency code of its payments, null when the bank doesn't say.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// When a standing order next pays, null for a direct debit or when the bank doesn't say.
    /// </summary>
    public DateTime? NextOn { get; init; }

    /// <summary>
    /// What a standing order next pays, null for a direct debit or when the bank doesn't say.
    /// </summary>
    public decimal? NextAmount { get; init; }

    /// <summary>
    /// When a direct debit last paid, null for a standing order or when the bank doesn't say.
    /// </summary>
    public DateTime? LastPaidOn { get; init; }

    /// <summary>
    /// What a direct debit last paid, null for a standing order or when the bank doesn't say.
    /// </summary>
    public decimal? LastPaid { get; init; }

    /// <summary>
    /// When a standing order ends, null for a direct debit or when it has no end.
    /// </summary>
    public DateTime? EndsOn { get; init; }

    /// <summary>
    /// When the bank reported it.
    /// </summary>
    public required DateTime AsOf { get; init; }
}
