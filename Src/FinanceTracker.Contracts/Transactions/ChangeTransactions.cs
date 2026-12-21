using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One change to many transactions, those chosen or every one a filter matches. Validated by
/// <see cref="Validation.ChangeTransactionsValidator"/>.
/// </summary>
public class ChangeTransactions
{
    /// <summary>
    /// The most transactions one change reaches.
    /// </summary>
    public const int MaxTransactions = 2000;

    /// <summary>
    /// The transactions chosen. Empty when <see cref="Filter"/> says which.
    /// </summary>
    public IReadOnlyList<Guid> TransactionIds { get; init; } = [];

    /// <summary>
    /// Every transaction these filters match, as the transactions page shows them. Null when
    /// <see cref="TransactionIds"/> says which.
    /// </summary>
    public FilterTransactions? Filter { get; init; }

    /// <summary>
    /// What's done to each.
    /// </summary>
    public BulkChange Change { get; init; }

    /// <summary>
    /// The tags added or taken off, for <see cref="BulkChange.AddTags"/> and <see cref="BulkChange.RemoveTags"/>.
    /// </summary>
    public IReadOnlyList<Guid> TagIds { get; init; } = [];

    /// <summary>
    /// The bill each pays, null for none, for <see cref="BulkChange.PayBill"/>.
    /// </summary>
    public Guid? BillId { get; init; }

    /// <summary>
    /// The debt each pays off, null for none, for <see cref="BulkChange.PayDebt"/>.
    /// </summary>
    public Guid? DebtId { get; init; }

    /// <summary>
    /// The asset each paid money into or took it out of, null for none, for <see cref="BulkChange.PayIntoAsset"/>.
    /// </summary>
    public Guid? AssetId { get; init; }

    /// <summary>
    /// Whether each changes <see cref="AssetId"/>'s value or is a cost of owning it, for
    /// <see cref="BulkChange.PayIntoAsset"/>.
    /// </summary>
    public AssetLinkKind AssetKind { get; init; }

    /// <summary>
    /// The household member each belongs to, null for the household as a whole, for <see cref="BulkChange.BelongTo"/>.
    /// </summary>
    public Guid? HouseholdMemberId { get; init; }

    /// <summary>
    /// Who's paying the money back, for <see cref="BulkChange.ExpectMoneyBack"/>. Null when it isn't said.
    /// </summary>
    public string? From { get; init; }
}
