using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.BulkChanges;

/// <summary>
/// What a bulk change says, in its menu, its confirm and once it's done.
/// </summary>
public static class BulkChangeText
{
    /// <summary>
    /// The changes offered, in the order the menu shows them.
    /// </summary>
    public static IReadOnlyList<BulkChange> All { get; } =
    [
        BulkChange.AddTags, BulkChange.RemoveTags, BulkChange.MarkAsTransfer, BulkChange.MarkNotATransfer,
        BulkChange.PayBill, BulkChange.PayDebt, BulkChange.PayIntoAsset, BulkChange.ExpectMoneyBack,
        BulkChange.BelongTo
    ];

    /// <summary>
    /// The menu item, e.g. <c>Add tags</c>.
    /// </summary>
    /// <param name="change">The change.</param>
    public static string Label(BulkChange change) => change switch
    {
        BulkChange.AddTags => "Add tags",
        BulkChange.RemoveTags => "Remove tags",
        BulkChange.MarkAsTransfer => "It's a transfer",
        BulkChange.MarkNotATransfer => "Not a transfer",
        BulkChange.PayBill => "Pays a bill",
        BulkChange.PayDebt => "Pays off a debt",
        BulkChange.PayIntoAsset => "Into or out of an asset",
        BulkChange.ExpectMoneyBack => "Expecting money back",
        BulkChange.BelongTo => "Who they belong to",
        _ => change.ToString()
    };

    /// <summary>
    /// The verb on the confirm's button, e.g. <c>Tag</c>.
    /// </summary>
    /// <param name="change">The change.</param>
    public static string Verb(BulkChange change) => change switch
    {
        BulkChange.AddTags => "Tag",
        BulkChange.RemoveTags => "Untag",
        BulkChange.MarkAsTransfer => "Mark",
        BulkChange.MarkNotATransfer => "Mark",
        BulkChange.PayBill => "Link",
        BulkChange.PayDebt => "Link",
        BulkChange.PayIntoAsset => "Link",
        BulkChange.ExpectMoneyBack => "Expect",
        BulkChange.BelongTo => "Change",
        _ => "Change"
    };

    /// <summary>
    /// The confirm's title, e.g. <c>Tag 48 transactions</c>.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="count">How many transactions.</param>
    public static string Title(BulkChange change, int count) => change switch
    {
        BulkChange.AddTags => $"Tag {Count(count)}",
        BulkChange.RemoveTags => $"Take tags off {Count(count)}",
        BulkChange.MarkAsTransfer => $"Mark {Count(count)} as transfers",
        BulkChange.MarkNotATransfer => $"Mark {Count(count)} as not transfers",
        BulkChange.PayBill => $"Link {Count(count)} to a bill",
        BulkChange.PayDebt => $"Link {Count(count)} to a debt",
        BulkChange.PayIntoAsset => $"Link {Count(count)} to an asset",
        BulkChange.ExpectMoneyBack => $"Expect money back for {Count(count)}",
        BulkChange.BelongTo => $"Who {Count(count)} belong to",
        _ => $"Change {Count(count)}"
    };

    /// <summary>
    /// What the user's told once it's done, e.g. <c>Tagged 46 transactions. 2 were left as they were.</c>
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="changed">What it did.</param>
    public static string Done(BulkChange change, ChangedTransactions changed)
    {
        ArgumentNullException.ThrowIfNull(changed);

        string done = change switch
        {
            BulkChange.AddTags => $"Tagged {Count(changed.Changed)}",
            BulkChange.RemoveTags => $"Took tags off {Count(changed.Changed)}",
            BulkChange.MarkAsTransfer => $"Marked {Count(changed.Changed)} as transfers",
            BulkChange.MarkNotATransfer => $"Marked {Count(changed.Changed)} as not transfers",
            BulkChange.PayBill => $"Linked {Count(changed.Changed)}",
            BulkChange.PayDebt => $"Linked {Count(changed.Changed)}",
            BulkChange.PayIntoAsset => $"Linked {Count(changed.Changed)}",
            BulkChange.ExpectMoneyBack => $"Expecting money back for {Count(changed.Changed)}",
            BulkChange.BelongTo => $"Said who {Count(changed.Changed)} belong to",
            _ => $"Changed {Count(changed.Changed)}"
        };

        if (changed.Skipped == 0)
        {
            return done;
        }

        if (changed.Skipped == 1)
        {
            return $"{done}. 1 was left as it was.";
        }

        return $"{done}. {changed.Skipped:n0} were left as they were.";
    }

    /// <summary>
    /// What a change leaves as it was, said in its confirm. Empty when it fits every transaction.
    /// </summary>
    /// <param name="change">The change.</param>
    public static string LeavesAlone(BulkChange change) => change switch
    {
        BulkChange.AddTags => "Split transactions are left as they are, as their parts have the tags.",
        BulkChange.RemoveTags =>
            "Split transactions, and those without the tags, are left as they are.",
        BulkChange.ExpectMoneyBack =>
            "Each payment's whole amount is expected back within 14 days. Money in is left as it is.",
        BulkChange.BelongTo => "Only your own accounts' transactions change. Rules leave them as you say from now on.",
        _ => string.Empty
    };

    /// <summary>
    /// e.g. <c>48 transactions</c>.
    /// </summary>
    /// <param name="count">How many.</param>
    public static string Count(int count)
    {
        if (count == 1)
        {
            return "1 transaction";
        }

        return $"{count:n0} transactions";
    }
}
