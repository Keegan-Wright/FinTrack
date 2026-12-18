namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A transaction on an account.
/// </summary>
public sealed record EnableBankingTransaction
{
    /// <summary>
    /// The bank's reference for it, the steadiest id there is when the bank gives one.
    /// </summary>
    public string? EntryReference { get; init; }

    /// <summary>
    /// How much. Banks differ in how they sign it, so <see cref="CreditDebitIndicator"/> says which way it went.
    /// </summary>
    public required EnableBankingAmount TransactionAmount { get; init; }

    /// <summary>
    /// <c>CRDT</c> for money in, <c>DBIT</c> for money out.
    /// </summary>
    public required string CreditDebitIndicator { get; init; }

    /// <summary>
    /// <c>BOOK</c> once settled, <c>PDNG</c> or <c>HOLD</c> while pending.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Who was paid.
    /// </summary>
    public EnableBankingParty? Creditor { get; init; }

    /// <summary>
    /// Who paid.
    /// </summary>
    public EnableBankingParty? Debtor { get; init; }

    /// <summary>
    /// The bank's code for the kind of transaction.
    /// </summary>
    public EnableBankingBankTransactionCode? BankTransactionCode { get; init; }

    /// <summary>
    /// The day it was booked.
    /// </summary>
    public DateOnly? BookingDate { get; init; }

    /// <summary>
    /// The day it took effect.
    /// </summary>
    public DateOnly? ValueDate { get; init; }

    /// <summary>
    /// The day it was made.
    /// </summary>
    public DateOnly? TransactionDate { get; init; }

    /// <summary>
    /// Its reference.
    /// </summary>
    public string? ReferenceNumber { get; init; }

    /// <summary>
    /// The payment's description, a line at a time.
    /// </summary>
    public List<string>? RemittanceInformation { get; init; }
}
