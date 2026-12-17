using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

/// <summary>
/// What filters, searches, sorting and reports read of a transaction. A whole <see cref="BankTransaction"/> has it, as
/// does one read with only these columns, which saves decrypting the rest.
/// </summary>
public interface ITransactionFacts
{
    /// <summary>
    /// The transaction's id.
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// The user it belongs to.
    /// </summary>
    Guid UserId { get; }

    /// <summary>
    /// The account it's on.
    /// </summary>
    Guid AccountId { get; }

    /// <summary>
    /// The bank's description.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Money in or out.
    /// </summary>
    TransactionType Type { get; }

    /// <summary>
    /// The bank's category.
    /// </summary>
    string Category { get; }

    /// <summary>
    /// The amount, negative for money out.
    /// </summary>
    decimal Amount { get; }

    /// <summary>
    /// Its ISO currency code, e.g. GBP.
    /// </summary>
    string Currency { get; }

    /// <summary>
    /// When it happened, in UTC.
    /// </summary>
    DateTime OccurredAt { get; }

    /// <summary>
    /// Whether it's a transfer and with what, null when that hasn't been decided.
    /// </summary>
    TransferInfo? Transfer { get; }

    /// <summary>
    /// The bank's classifications less the hidden ones.
    /// </summary>
    IEnumerable<string> VisibleProviderClassifications { get; }

    /// <summary>
    /// The user's tags on it, by id.
    /// </summary>
    IReadOnlyCollection<Guid> CustomClassificationIds { get; }

    /// <summary>
    /// The parts the user split it into, empty when it isn't split.
    /// </summary>
    IReadOnlyList<TransactionSplit> Splits { get; }

    /// <summary>
    /// The note on it, null for none.
    /// </summary>
    string? Note { get; }

    /// <summary>
    /// Whether the user split it.
    /// </summary>
    bool IsSplit { get; }

    /// <summary>
    /// Whether it belongs in income and spending totals, every transaction does unless it's decided to be a transfer.
    /// </summary>
    bool CountsAsIncomeOrSpending { get; }
}
