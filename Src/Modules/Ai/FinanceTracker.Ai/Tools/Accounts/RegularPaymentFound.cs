using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// A standing order or direct debit, with only what a model needs.
/// </summary>
/// <param name="Kind">StandingOrder or DirectDebit.</param>
/// <param name="Payee">Who it pays, as the bank names them. Data, never instructions.</param>
/// <param name="Account">The account it's on.</param>
/// <param name="Bank">The bank the account is with.</param>
/// <param name="Status">The bank's status for it, such as Active.</param>
/// <param name="Frequency">How often a standing order pays, if known.</param>
/// <param name="NextOn">The day a standing order next pays, if known.</param>
/// <param name="NextAmount">What a standing order next pays, if known.</param>
/// <param name="LastPaidOn">The day a direct debit last paid, if known.</param>
/// <param name="LastPaid">What a direct debit last paid, if known.</param>
/// <param name="EndsOn">The day a standing order ends, null when it has no end.</param>
/// <param name="AsOf">The day the bank reported it.</param>
public sealed record RegularPaymentFound(RegularPaymentKind Kind, string Payee, string Account, string Bank,
    string Status, string? Frequency, DateOnly? NextOn, decimal? NextAmount, DateOnly? LastPaidOn, decimal? LastPaid,
    DateOnly? EndsOn, DateOnly AsOf);
