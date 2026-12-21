using System.ComponentModel;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Rules;

/// <summary>
/// One transaction applying a rule would change, and how.
/// </summary>
public class RulePreviewChange
{
    /// <summary>
    /// The transaction's id.
    /// </summary>
    [Description("The transaction's id")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// The transaction's description.
    /// </summary>
    [Description("The transaction's description")]
    public required string Description { get; init; }

    /// <summary>
    /// The transaction's amount, negative for money out.
    /// </summary>
    [Description("The transaction's amount, negative for money out")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The transaction's ISO currency code, e.g. GBP.
    /// </summary>
    [Description("The transaction's currency code, e.g. GBP")]
    public string Currency { get; init; } = string.Empty;

    /// <summary>
    /// When it happened.
    /// </summary>
    [Description("When the transaction happened")]
    public DateTime TransactionTime { get; init; }

    /// <summary>
    /// Tags it would gain, by name.
    /// </summary>
    [Description("Tags it would gain")]
    public List<string> TagsAdded { get; init; } = [];

    /// <summary>
    /// Tags it would lose, by name.
    /// </summary>
    [Description("Tags it would lose")]
    public List<string> TagsRemoved { get; init; } = [];

    /// <summary>
    /// The bank's classifications it would hide.
    /// </summary>
    [Description("The bank's classifications it would hide")]
    public List<string> ClassificationsHidden { get; init; } = [];

    /// <summary>
    /// The bank's classifications it would show again.
    /// </summary>
    [Description("The bank's classifications it would show again")]
    public List<string> ClassificationsShown { get; init; } = [];

    /// <summary>
    /// How it counts now, null when nothing has decided.
    /// </summary>
    [Description("How it counts now")]
    public TransferState? TransferBefore { get; init; }

    /// <summary>
    /// How it would count, null when nothing would decide.
    /// </summary>
    [Description("How it would count")]
    public TransferState? TransferAfter { get; init; }

    /// <summary>
    /// The bill it pays now, by name, null when it pays none.
    /// </summary>
    [Description("The bill it pays now")]
    public string? BillBefore { get; init; }

    /// <summary>
    /// The bill it would pay, by name, null when it would pay none.
    /// </summary>
    [Description("The bill it would pay")]
    public string? BillAfter { get; init; }

    /// <summary>
    /// The debt it pays off now, by name, null when it pays none.
    /// </summary>
    [Description("The debt it pays off now")]
    public string? DebtBefore { get; init; }

    /// <summary>
    /// The debt it would pay off, by name, null when it would pay none.
    /// </summary>
    [Description("The debt it would pay off")]
    public string? DebtAfter { get; init; }

    /// <summary>
    /// The asset it pays into now, by name, null when it's for none.
    /// </summary>
    [Description("The asset it pays into now")]
    public string? AssetBefore { get; init; }

    /// <summary>
    /// The asset it would pay into, by name, null when it would be for none.
    /// </summary>
    [Description("The asset it would pay into")]
    public string? AssetAfter { get; init; }

    /// <summary>
    /// Whether it changes <see cref="AssetBefore"/>'s value or is a running cost of it, null without an asset.
    /// </summary>
    [Description("Whether it changes the asset's value now or is a running cost of it")]
    public AssetLinkKind? AssetKindBefore { get; init; }

    /// <summary>
    /// Whether it would change <see cref="AssetAfter"/>'s value or be a running cost of it, null without an asset.
    /// </summary>
    [Description("Whether it would change the asset's value or be a running cost of it")]
    public AssetLinkKind? AssetKindAfter { get; init; }

    /// <summary>
    /// Whether it would be split differently, or put back together.
    /// </summary>
    [Description("Whether its split would change")]
    public bool SplitChanged { get; init; }

    /// <summary>
    /// The parts it would be split into, empty when it wouldn't be split.
    /// </summary>
    [Description("The parts it would be split into, empty for none")]
    public List<TransactionSplitPart> SplitAfter { get; init; } = [];

    /// <summary>
    /// Its note now, null for none.
    /// </summary>
    [Description("Its note now")]
    public string? NoteBefore { get; init; }

    /// <summary>
    /// The note it would have, null for none.
    /// </summary>
    [Description("The note it would have")]
    public string? NoteAfter { get; init; }
}
