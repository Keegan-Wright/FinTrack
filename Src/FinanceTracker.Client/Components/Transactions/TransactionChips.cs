using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Client.Components.Debts;
using FinanceTracker.Client.Components.Rules;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// What a transaction is for and how it's tagged, the bill, subscription, debt and savings goals it pays or
/// counts towards first, then who it belongs to, whether it's split, its return and warranty dates, its documents, the
/// user's tags, then the bank's classifications.
/// </summary>
public static class TransactionChips
{
    /// <param name="transaction">The transaction.</param>
    /// <param name="linksOnly">Only the bill, subscription, debt, asset, goals, who it belongs to, split, return and
    /// warranty dates and documents, for the compact phone list.</param>
    public static IReadOnlyList<TransactionChip> For(Transaction transaction, bool linksOnly = false)
    {
        List<TransactionChip> chips = [];

        if (Bill(transaction.Bill) is { } bill)
        {
            chips.Add(bill);
        }

        if (Debt(transaction.Debt) is { } debt)
        {
            chips.Add(debt);
        }

        if (Asset(transaction.Asset, transaction.Amount) is { } asset)
        {
            chips.Add(asset);
        }

        chips.AddRange(transaction.SavingsGoals.Select(Goal));

        // On the phone list too, as Just me leaves it out for anyone else
        if (transaction.BelongsToName is { } belongsTo)
        {
            chips.Add(new TransactionChip(belongsTo, TransactionChipKind.Tag, Icons.Material.Outlined.Person, null,
                BelongsToTitle(belongsTo)));
        }

        // On the phone list too, the amount shown there isn't all one thing
        if (transaction.Splits.Count > 0)
        {
            chips.Add(new TransactionChip($"Split {transaction.Splits.Count} ways", TransactionChipKind.Tag,
                Icons.Material.Outlined.CallSplit, null, SplitText.Summary(transaction)));
        }

        if (transaction.ReturnBy is { } returnBy)
        {
            chips.Add(new TransactionChip(PurchaseDatesText.ReturnByChip(returnBy), TransactionChipKind.Tag,
                Icons.Material.Outlined.AssignmentReturn, null, PurchaseDatesText.ReturnByTitle(returnBy)));
        }

        if (transaction.WarrantyUntil is { } warrantyUntil)
        {
            chips.Add(new TransactionChip(PurchaseDatesText.WarrantyChip(warrantyUntil), TransactionChipKind.Tag,
                Icons.Material.Outlined.VerifiedUser, null, PurchaseDatesText.WarrantyTitle(warrantyUntil)));
        }

        if (transaction.DocumentKinds.Count > 0)
        {
            chips.Add(new TransactionChip(DocumentText.Chip(transaction.DocumentKinds), TransactionChipKind.Tag,
                Icons.Material.Outlined.Description, null, DocumentText.ChipTitle(transaction.DocumentKinds.Count)));
        }

        if (linksOnly)
        {
            return chips;
        }

        chips.AddRange(transaction.CustomTags.Select(tag => Tag(transaction, tag)));

        chips.AddRange(transaction.BankClassifications.Select(static x =>
            new TransactionChip(x, TransactionChipKind.Bank, null, null, "From your bank")));

        return chips;
    }

    /// <summary>
    /// Null when it pays no bill, or the user said it pays none.
    /// </summary>
    /// <param name="bill">The bill.</param>
    private static TransactionChip? Bill(TransactionBill? bill)
    {
        if (bill?.BillName is not { } name)
        {
            return null;
        }

        string reason = LowerFirst(BillText.Reason(bill));

        // Another person's bill isn't on the user's Bills page, so it's only named
        string? href = bill.OwnerName is null ? "Bills" : null;

        if (bill.IsSubscription)
        {
            return new TransactionChip(name, TransactionChipKind.Link, Icons.Material.Outlined.Autorenew, href,
                $"Pays {BillText.Whose(bill.OwnerName)} subscription {name}, {reason}");
        }

        return new TransactionChip(name, TransactionChipKind.Link, Icons.Material.Outlined.EventRepeat, href,
            $"Pays {name}, {reason}");
    }

    /// <summary>
    /// Null when it pays off no debt, or the user said it pays none.
    /// </summary>
    /// <param name="debt">The debt.</param>
    private static TransactionChip? Debt(TransactionDebt? debt)
    {
        if (debt?.DebtName is not { } name || debt.DebtId is not { } debtId)
        {
            return null;
        }

        string reason = LowerFirst(DebtText.Reason(debt.DecidedBy, debt.RuleName, debt.OwnerName));

        // Another person's debt has no page of the user's to open
        string? href = debt.OwnerName is null ? $"Debts/{debtId}" : null;

        return new TransactionChip(name, TransactionChipKind.Link, Icons.Material.Outlined.CreditScore, href,
            $"Pays off {name}, {reason}");
    }

    /// <summary>
    /// Null when it's for no asset, or the user said it's for none.
    /// </summary>
    /// <param name="asset">The asset.</param>
    /// <param name="amount">The transaction's amount, which says whether money went in or came out.</param>
    private static TransactionChip? Asset(TransactionAsset? asset, decimal amount)
    {
        if (asset?.AssetName is not { } name || asset.AssetId is not { } assetId)
        {
            return null;
        }

        string reason = LowerFirst(AssetText.Reason(asset));

        // Another person's asset may only be named here, not shared with the user, so it has no page to open
        string? href = asset.OwnerName is null ? $"Assets/{assetId}" : null;

        return new TransactionChip(name, TransactionChipKind.Link, Icons.Material.Outlined.Home, href,
            $"{AssetText.LinkLabel(amount, asset.Kind)} {name}, {reason}");
    }

    /// <summary>
    /// What the chip for who a transaction belongs to says on hover, e.g. <c>Belongs to Sam Example</c>.
    /// </summary>
    /// <param name="belongsTo">Who it belongs to, "You" for the user.</param>
    private static string BelongsToTitle(string belongsTo)
    {
        if (belongsTo == "You")
        {
            return "Belongs to you";
        }

        return $"Belongs to {belongsTo}";
    }

    /// <summary>
    /// The chip for a savings goal the transaction counts towards.
    /// </summary>
    /// <param name="goal">The goal.</param>
    private static TransactionChip Goal(TransactionSavingsGoal goal) =>
        new(goal.Name, TransactionChipKind.Link, Icons.Material.Outlined.Savings, "SavingsGoals",
            $"Counts towards {goal.Name}");

    /// <summary>
    /// The chip for one of the user's tags, saying which rule added it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tag">The tag.</param>
    private static TransactionChip Tag(Transaction transaction, string tag)
    {
        if (RuleText.TaggedBy(transaction, tag) is { } ruleName)
        {
            return new TransactionChip(tag, TransactionChipKind.Tag, Icons.Material.Outlined.Rule, null,
                $"From your rule {ruleName}");
        }

        return new TransactionChip(tag, TransactionChipKind.Tag, Icons.Material.Outlined.Sell, null, null);
    }

    /// <summary>
    /// <c>Chosen by you</c> as <c>chosen by you</c> to follow a comma, leaving a rule's name as it is.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string LowerFirst(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        return char.ToLowerInvariant(text[0]) + text[1..];
    }
}
