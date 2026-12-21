using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// What's said about splitting a transaction, and the sums the split dialog checks.
/// </summary>
public static class SplitText
{
    /// <summary>
    /// The menu and details action. <c>Split</c>, <c>Edit split</c> once it's split, or why it can't be split yet.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string ActionLabel(Transaction transaction)
    {
        if (transaction.Pending)
        {
            return "Split once it's settled";
        }

        if (transaction.Splits.Count > 0)
        {
            return "Edit split";
        }

        return "Split";
    }

    /// <summary>
    /// The parts to start the dialog with the split as it is, or two empty parts.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static List<SplitPartDraft> Drafts(Transaction transaction)
    {
        if (transaction.Splits.Count == 0)
        {
            return [new SplitPartDraft(), new SplitPartDraft()];
        }

        return transaction.Splits.Select(static x => new SplitPartDraft
        {
            Amount = Math.Abs(x.Amount),
            TagId = x.TagId ?? Guid.Empty,
            Note = x.Note,
            HouseholdMemberId = x.HouseholdMemberId ?? Guid.Empty
        }).ToList();
    }

    /// <summary>
    /// The transaction in two halves, the user's and <paramref name="householdMemberId"/>'s, any odd penny the
    /// user's. The user's half keeps the first part's tag.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="parts">The parts as they are.</param>
    /// <param name="householdMemberId">Who the other half is for.</param>
    public static List<SplitPartDraft> Halve(Transaction transaction, IReadOnlyList<SplitPartDraft> parts,
        Guid householdMemberId)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(parts);

        decimal total = Math.Abs(transaction.Amount);
        decimal theirs = Math.Round(total / 2, 2, MidpointRounding.ToZero);
        Guid tagId = Guid.Empty;

        if (parts.Count > 0)
        {
            tagId = parts[0].TagId;
        }

        return
        [
            new SplitPartDraft { Amount = total - theirs, TagId = tagId },
            new SplitPartDraft { Amount = theirs, TagId = tagId, HouseholdMemberId = householdMemberId }
        ];
    }

    /// <summary>
    /// How much of the transaction the parts haven't covered yet, below nothing when they come to more.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="parts">The parts.</param>
    public static decimal Remaining(Transaction transaction, IEnumerable<SplitPartDraft> parts) =>
        Math.Abs(transaction.Amount) - parts.Sum(static x => x.Amount);

    /// <summary>
    /// e.g. <c>£10.00 left to split</c>.
    /// </summary>
    /// <param name="remaining">What's left to split.</param>
    /// <param name="currency">The transaction's currency.</param>
    public static string RemainingText(decimal remaining, string? currency)
    {
        if (remaining > 0)
        {
            return $"{CurrencyFormatter.Format(remaining, currency)} left to split";
        }

        if (remaining < 0)
        {
            return $"{CurrencyFormatter.Format(-remaining, currency)} more than the transaction";
        }

        return "The parts add up";
    }

    /// <summary>
    /// Whether the parts can be saved: two to <see cref="SplitTransaction.MaxParts"/> of them, none empty, adding up
    /// to the transaction with short notes.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="parts">The parts.</param>
    public static bool CanSave(Transaction transaction, IReadOnlyList<SplitPartDraft> parts)
    {
        if (parts.Count is < 2 or > SplitTransaction.MaxParts)
        {
            return false;
        }

        if (parts.Any(static x => x.Amount <= 0 || x.Note?.Length > SplitTransaction.MaxNoteLength))
        {
            return false;
        }

        return Remaining(transaction, parts) == 0;
    }

    /// <summary>
    /// The parts as the API takes them, signed like the transaction.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="parts">The parts as filled in.</param>
    public static SplitTransaction Request(Transaction transaction, IEnumerable<SplitPartDraft> parts)
    {
        int sign = Math.Sign(transaction.Amount);

        return new SplitTransaction
        {
            Parts = parts.Select(x => new SplitTransactionPart
            {
                Amount = sign * x.Amount,
                TagId = x.TagId == Guid.Empty ? null : x.TagId,
                Note = x.Note,
                HouseholdMemberId = x.HouseholdMemberId == Guid.Empty ? null : x.HouseholdMemberId
            }).ToList()
        };
    }

    /// <summary>
    /// The tags a part can have. The user's own, and those already on <paramref name="transaction"/>'s parts, which on
    /// a shared one may be the other person's.
    /// </summary>
    /// <param name="own">The user's own tags.</param>
    /// <param name="transaction">The transaction.</param>
    public static List<Classification> TagChoices(IReadOnlyList<Classification> own, Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(transaction);

        List<Classification> choices = own.ToList();

        foreach (TransactionSplitPart part in transaction.Splits)
        {
            if (part is not { TagId: { } tagId, Tag: { } tag } || choices.Exists(x => x.ClassificationId == tagId))
            {
                continue;
            }

            choices.Add(new Classification { ClassificationId = tagId, Tag = tag });
        }

        return choices;
    }

    /// <summary>
    /// A part as a line, e.g. <c>£12.50 Groceries</c>, or <c>£12.50 Groceries for Sam Smith</c> when someone in the
    /// household owes it.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="currency">The transaction's currency, which its parts are in.</param>
    public static string PartText(TransactionSplitPart part, string? currency)
    {
        ArgumentNullException.ThrowIfNull(part);

        string text = $"{CurrencyFormatter.Format(Math.Abs(part.Amount), currency)} {part.Tag ?? "untagged"}";

        if (part.HouseholdMember is { } member)
        {
            return $"{text} for {member}";
        }

        return text;
    }

    /// <summary>
    /// The split chip's tooltip, e.g. <c>Split into £60.00 Groceries, £40.00 untagged</c>.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string Summary(Transaction transaction) =>
        $"Split into {string.Join(", ", transaction.Splits.Select(x => PartText(x, transaction.Currency)))}";
}
