using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// A transaction read with only the columns filters, sorting and reports need, see <see cref="ITransactionFacts"/>.
/// Much cheaper than a whole <see cref="BankTransaction"/>, as the rest isn't decrypted. Its row's integrity tag isn't
/// checked, which needs every column, so what's shown of a transaction comes from the whole row.
/// </summary>
internal sealed class TransactionFacts : ITransactionFacts
{
    private readonly IReadOnlyCollection<string> _providerClassifications;
    private readonly IReadOnlyList<HiddenClassification>? _hiddenClassifications;

    /// <param name="id">The transaction's id.</param>
    /// <param name="userId">The user it belongs to.</param>
    /// <param name="accountId">The account it's on.</param>
    /// <param name="description">The bank's description.</param>
    /// <param name="type">Money in or out.</param>
    /// <param name="category">The bank's category.</param>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">Its ISO currency code.</param>
    /// <param name="occurredAt">When it happened, in UTC.</param>
    /// <param name="transfer">Whether it's a transfer.</param>
    /// <param name="providerClassifications">The bank's classifications, all of them.</param>
    /// <param name="hiddenClassifications">Those hidden, null on a row from before hiding existed.</param>
    /// <param name="customClassificationIds">The user's tags on it.</param>
    /// <param name="splits">Its parts, null on a row from before splitting existed.</param>
    /// <param name="note">The note on it, null for none.</param>
    public TransactionFacts(Guid id, Guid userId, Guid accountId, string description, TransactionType type,
        string category, decimal amount, string currency, DateTime occurredAt, TransferInfo? transfer,
        IReadOnlyCollection<string> providerClassifications,
        IReadOnlyList<HiddenClassification>? hiddenClassifications,
        IReadOnlyCollection<Guid> customClassificationIds, IReadOnlyList<TransactionSplit>? splits, string? note)
    {
        Id = id;
        UserId = userId;
        AccountId = accountId;
        Description = description;
        Type = type;
        Category = category;
        Amount = amount;
        Currency = currency;
        OccurredAt = occurredAt;
        Transfer = transfer;
        _providerClassifications = providerClassifications;
        _hiddenClassifications = hiddenClassifications;
        CustomClassificationIds = customClassificationIds;
        Splits = splits ?? [];
        Note = note;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public Guid UserId { get; }

    /// <inheritdoc/>
    public Guid AccountId { get; }

    /// <inheritdoc/>
    public string Description { get; }

    /// <inheritdoc/>
    public TransactionType Type { get; }

    /// <inheritdoc/>
    public string Category { get; }

    /// <inheritdoc/>
    public decimal Amount { get; }

    /// <inheritdoc/>
    public string Currency { get; }

    /// <inheritdoc/>
    public DateTime OccurredAt { get; }

    /// <inheritdoc/>
    public TransferInfo? Transfer { get; }

    /// <inheritdoc/>
    public IEnumerable<string> VisibleProviderClassifications =>
        HiddenClassification.Visible(_providerClassifications, _hiddenClassifications);

    /// <inheritdoc/>
    public IReadOnlyCollection<Guid> CustomClassificationIds { get; }

    /// <inheritdoc/>
    public IReadOnlyList<TransactionSplit> Splits { get; }

    /// <inheritdoc/>
    public bool IsSplit => Splits.Count > 0;

    /// <inheritdoc/>
    public string? Note { get; }

    /// <inheritdoc/>
    public bool CountsAsIncomeOrSpending => Transfer?.Decision is not TransferDecision.Transfer;

    /// <summary>
    /// Reads <paramref name="transactions"/> as facts, decrypting only the columns they need.
    /// </summary>
    /// <param name="transactions">The transactions, filtered as far as the database can.</param>
    public static IQueryable<TransactionFacts> Read(IQueryable<BankTransaction> transactions) =>
        transactions.Select(static x => new TransactionFacts(x.Id, x.UserId, x.AccountId, x.Description, x.Type,
            x.Category, x.Amount, x.Currency, x.OccurredAt, x.Transfer, x.ProviderClassifications,
            x.HiddenClassifications, x.CustomClassificationIds, x.Splits, x.Note));
}
