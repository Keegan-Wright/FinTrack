using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

/// <summary>
/// A transaction on a <see cref="BankAccount"/>. Its own aggregate as the set is unbounded.
/// </summary>
public sealed partial class BankTransaction : AggregateRoot, IBelongsToAccount, IBelongsToHouseholdMember,
    ITransactionFacts
{
    /// <summary>
    /// The bank's category for a card purchase, see <see cref="IsRefund"/>.
    /// </summary>
    private const string PurchaseCategory = "PURCHASE";

    /// <summary>
    /// The category of one whose source gives none, such as a file or Enable Banking, in TrueLayer's words for that.
    /// </summary>
    public const string UnknownCategory = "UNKNOWN";

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BankTransaction()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="accountId">The account it's on.</param>
    /// <param name="details">What the provider reports for it.</param>
    private BankTransaction(Guid userId, Guid accountId, TransactionDetails details) : base(userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(details.ExternalId);

        AccountId = accountId;
        ExternalId = details.ExternalId;
        UpdateFromSync(details);
    }

    /// <inheritdoc/>
    public Guid AccountId { get; private set; }

    /// <summary>
    /// The import it came in with, null when it was synced.
    /// </summary>
    public Guid? ImportId { get; private set; }

    /// <summary>
    /// The provider's id for it.
    /// </summary>
    public string ExternalId { get; private set; }

    /// <summary>
    /// The bank's description, usually who it was with.
    /// </summary>
    public string Description { get; private set; }

    /// <summary>
    /// Whether money went out or came in.
    /// </summary>
    public TransactionType Type { get; private set; }

    /// <summary>
    /// The provider's category for it, e.g. a purchase or a transfer.
    /// </summary>
    public string Category { get; private set; }

    /// <summary>
    /// How much it was, negative for money going out.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Its currency code, e.g. GBP.
    /// </summary>
    public string Currency { get; private set; }

    /// <summary>
    /// When it happened, in UTC.
    /// </summary>
    public DateTime OccurredAt { get; private set; }

    /// <summary>
    /// Whether the bank hasn't settled it yet.
    /// </summary>
    public bool IsPending { get; private set; }

    /// <summary>
    /// Whether the provider labels it a transfer. Only a hint, many aren't between the user's own accounts.
    /// </summary>
    public bool LabelledAsTransfer { get; private set; }

    /// <summary>
    /// The provider's raw details of who the transaction was with.
    /// </summary>
    public TransactionMetadata Metadata { get; private set; }

    /// <summary>
    /// Whether the transaction belongs in income and spending totals, every transaction does unless it's decided to
    /// be a transfer.
    /// </summary>
    public bool CountsAsIncomeOrSpending => Transfer?.Decision is not TransferDecision.Transfer;

    /// <summary>
    /// Whether it's money back on a purchase. Banks send card refunds under the purchase category, while salary and
    /// transfers come in under others.
    /// </summary>
    public bool IsRefund =>
        Amount > 0 && string.Equals(Category, PurchaseCategory, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A transaction new from a sync on <paramref name="account"/>.
    /// </summary>
    /// <param name="account">The account it's on.</param>
    /// <param name="details">What the provider reports for it.</param>
    public static BankTransaction Import(BankAccount account, TransactionDetails details)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(details);

        return new BankTransaction(account.UserId, account.Id, details);
    }

    /// <summary>
    /// A transaction read from a file and brought in with <paramref name="import"/>, settled, on the day it was where
    /// the user is.
    /// </summary>
    /// <param name="account">The account it's on.</param>
    /// <param name="import">The import it comes in with.</param>
    /// <param name="externalId">The id the import keeps it under, so the same row in a later file is known.</param>
    /// <param name="day">The day it happened.</param>
    /// <param name="description">What it was, usually who it was with.</param>
    /// <param name="amount">How much it was, negative for money going out.</param>
    /// <param name="reference">The bank's reference for it, if the file had one.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <exception cref="ArgumentException">The import is for another account.</exception>
    public static BankTransaction FromImport(BankAccount account, TransactionImport import, string externalId,
        DateOnly day, string description, decimal amount, string? reference, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(import);
        ArgumentNullException.ThrowIfNull(timeZone);

        if (import.AccountId != account.Id)
        {
            throw new ArgumentException($"Import {import.Id} isn't for account {account.Id}.", nameof(import));
        }

        TransactionType type = TransactionType.Credit;

        if (amount < 0)
        {
            type = TransactionType.Debit;
        }

        DateTime occurredAt = TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), timeZone);

        TransactionDetails details = new(externalId, description, type, UnknownCategory, amount, account.Currency,
            occurredAt, IsPending: false, ProviderClassifications: [],
            new TransactionMetadata(reference, null, null, null, null), LabelledAsTransfer: false);

        return new BankTransaction(account.UserId, account.Id, details) { ImportId = import.Id };
    }

    /// <summary>
    /// Takes in what a later sync reports for it. A split whose amount changes is undone, its tags stay on the whole.
    /// </summary>
    /// <param name="details">What the provider reports for it now.</param>
    /// <returns>Whether anything differed from what it held, so a sync counts real updates rather than every
    /// transaction the provider sent again.</returns>
    /// <exception cref="InvalidOperationException">The details are for another transaction.</exception>
    [MemberNotNull(nameof(Description), nameof(Category), nameof(Currency), nameof(Metadata))]
    public bool UpdateFromSync(TransactionDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (ExternalId is not null && ExternalId != details.ExternalId)
        {
            throw new InvalidOperationException(
                $"Cannot update transaction {Id} with details for a different transaction.");
        }

        bool changed = !Holds(details);

        // Parts that no longer add up would put the wrong amounts under their tags, the tags stay on the whole. A
        // rule's split goes whole, the rule splits it again at the new amount
        if (IsSplit && Amount != details.Amount)
        {
            ClearSplit();
        }

        Description = details.Description;
        Type = details.Type;
        Category = details.Category;
        Amount = details.Amount;
        Currency = details.Currency;
        OccurredAt = details.OccurredAt;
        IsPending = details.IsPending;
        Metadata = details.Metadata;
        LabelledAsTransfer = details.LabelledAsTransfer;

        _providerClassifications.Clear();
        _providerClassifications.AddRange(details.ProviderClassifications.Distinct());

        return changed;
    }

    /// <summary>
    /// Whether it already holds everything <paramref name="details"/> reports.
    /// </summary>
    /// <param name="details">What the provider reports for it.</param>
    private bool Holds(TransactionDetails details) =>
        Description == details.Description
        && Type == details.Type
        && Category == details.Category
        && Amount == details.Amount
        && Currency == details.Currency
        && OccurredAt == details.OccurredAt
        && IsPending == details.IsPending
        && Metadata == details.Metadata
        && LabelledAsTransfer == details.LabelledAsTransfer
        && _providerClassifications.SequenceEqual(details.ProviderClassifications.Distinct());

    /// <summary>
    /// On another person's transaction, what <paramref name="by"/> puts on it is theirs or the transaction owner's.
    /// Not a third person's shared with them, which would tell that person of a transaction they can't see, such as
    /// paying their bill, and the owner couldn't name it.
    /// </summary>
    /// <param name="itemOwnerId">Whose the tag, bill or debt is.</param>
    /// <param name="by">Who's putting it on.</param>
    /// <param name="what">What it is, for the message, e.g. <c>bill</c>.</param>
    /// <exception cref="InvalidOperationException">It's a third person's.</exception>
    private void EnsureEitherOfTheirs(Guid itemOwnerId, Guid by, string what)
    {
        if (by == UserId || itemOwnerId == by || itemOwnerId == UserId)
        {
            return;
        }

        throw new DomainRuleException(
            $"Only your own {what} or the transaction owner's can go on another person's transaction.");
    }

    /// <summary>
    /// Takes the tags and hidden bank classifications on <paramref name="other"/>, the same transaction as another
    /// person's copy of a joint account has it, adding to its own. Its note and return and warranty dates too, where
    /// it has none. With <paramref name="withSplit"/>, its split too
    /// when it isn't split itself. For merging the two copies of a joint account and splitting them again, the tags
    /// may be either person's.
    /// </summary>
    /// <param name="other">The other person's copy of the same transaction.</param>
    /// <param name="withSplit">Whether to take the split, which only the copy being shown decides.</param>
    public void TakeAnnotationsFrom(BankTransaction other, bool withSplit)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (withSplit && !IsSplit && other.IsSplit && other.Amount == Amount)
        {
            _splits.AddRange(other._splits);
            SplitRuleId = other.SplitRuleId;
            _customClassificationIds.Clear();
        }

        if (Note is null && other.Note is not null)
        {
            Note = other.Note;
            NoteRuleId = other.NoteRuleId;
        }

        NoteSetByUser |= other.NoteSetByUser;

        ReturnBy ??= other.ReturnBy;
        WarrantyUntil ??= other.WarrantyUntil;

        if (IsSplit)
        {
            _customClassificationIds.AddRange(_splits.Select(static x => x.TagId).OfType<Guid>()
                .Except(_customClassificationIds));
        }
        else
        {
            _customClassificationIds.AddRange(other._customClassificationIds.Except(_customClassificationIds));
        }

        foreach (HiddenClassification hidden in other._hiddenClassifications.Where(static x => x.HiddenByUser))
        {
            if (_providerClassifications.Contains(hidden.Classification, StringComparer.OrdinalIgnoreCase) &&

                !_hiddenClassifications.Exists(x => string.Equals(x.Classification, hidden.Classification,
                    StringComparison.OrdinalIgnoreCase)))
            {
                _hiddenClassifications.Add(hidden);
            }
        }

        TagsSetByUser |= other.TagsSetByUser;
    }
}
