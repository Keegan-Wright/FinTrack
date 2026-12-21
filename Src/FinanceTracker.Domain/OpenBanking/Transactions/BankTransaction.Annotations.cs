using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// What the user notes on it, its return and warranty dates, and whether it's interest.
public sealed partial class BankTransaction
{
    /// <summary>
    /// The bank's category for interest, paid or charged, see <see cref="IsInterest"/>.
    /// </summary>
    private const string InterestCategory = "INTEREST";

    /// <summary>
    /// The longest <see cref="Note"/>.
    /// </summary>
    public const int MaxNoteLength = 500;

    /// <summary>
    /// Whether the user says it's interest earned, or isn't, null to go by the bank's category.
    /// </summary>
    public bool? InterestChosen { get; private set; }

    /// <summary>
    /// Whether it's interest earned, as the user says or else as the bank's category says. Only money in, as
    /// interest charged comes under the same category.
    /// </summary>
    public bool IsInterest => InterestChosen ?? IsInterestByBank;

    /// <summary>
    /// Whether the bank's category says it's interest earned.
    /// </summary>
    private bool IsInterestByBank =>
        Amount > 0 && string.Equals(Category, InterestCategory, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The user's note on it, or one a rule gave, see <see cref="NoteRuleId"/>. Null for none.
    /// </summary>
    public string? Note { get; private set; }

    /// <summary>
    /// The rule that gave its <see cref="Note"/>, null when the user wrote it or there's none.
    /// </summary>
    public Guid? NoteRuleId { get; private set; }

    /// <summary>
    /// Whether the user has written or cleared its note, after which rules leave it alone.
    /// </summary>
    public bool NoteSetByUser { get; private set; }

    /// <summary>
    /// The last day what was bought can be taken back, null for none. Only money out has one.
    /// </summary>
    public DateOnly? ReturnBy { get; private set; }

    /// <summary>
    /// The last day what was bought is under warranty, null for none. Only money out has one.
    /// </summary>
    public DateOnly? WarrantyUntil { get; private set; }

    /// <summary>
    /// Records whether it's interest earned. The same as the bank's category goes back to following it.
    /// </summary>
    /// <param name="isInterest">Whether it's interest earned.</param>
    /// <returns>Whether that changed.</returns>
    /// <exception cref="DomainRuleException">It's money out, which can't be interest earned.</exception>
    public bool ChooseInterest(bool isInterest)
    {
        if (isInterest && Amount <= 0)
        {
            throw new DomainRuleException("Only money in can be interest earned.");
        }

        bool? chosen = isInterest;

        if (isInterest == IsInterestByBank)
        {
            chosen = null;
        }

        bool changed = chosen != InterestChosen;
        InterestChosen = chosen;

        return changed;
    }

    /// <summary>
    /// The user writes its note, or clears it with a blank one. From now on rules leave the note alone.
    /// </summary>
    /// <param name="note">The note, blank to clear it.</param>
    /// <returns>Whether anything changed.</returns>
    /// <exception cref="DomainRuleException">The note is longer than <see cref="MaxNoteLength"/>.</exception>
    public bool ChangeNote(string? note)
    {
        string? trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        if (trimmed?.Length > MaxNoteLength)
        {
            throw new DomainRuleException($"A note is at most {MaxNoteLength} characters.");
        }

        if (NoteSetByUser && Note == trimmed)
        {
            return false;
        }

        Note = trimmed;
        NoteRuleId = null;
        NoteSetByUser = true;

        return true;
    }

    /// <summary>
    /// Sets the last days what was bought can be returned and is under warranty, null to clear either.
    /// </summary>
    /// <param name="returnBy">The last day to return it, null for none.</param>
    /// <param name="warrantyUntil">The last day of its warranty, null for none.</param>
    /// <param name="timeZone">Where the user is, so the day it was bought is their day.</param>
    /// <returns>Whether anything changed.</returns>
    /// <exception cref="DomainRuleException">It's money in, or a date is before the day it was bought.</exception>
    public bool ChangePurchaseDates(DateOnly? returnBy, DateOnly? warrantyUntil, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        bool hasDates = returnBy is not null || warrantyUntil is not null;

        if (hasDates && Amount >= 0)
        {
            throw new DomainRuleException("Only money out has a return or warranty date.");
        }

        DateOnly boughtOn = OccurredAt.LocalDayIn(timeZone);

        if (returnBy < boughtOn)
        {
            throw new DomainRuleException("The return by date can't be before the day it was bought.");
        }

        if (warrantyUntil < boughtOn)
        {
            throw new DomainRuleException("The warranty can't end before the day it was bought.");
        }

        if (ReturnBy == returnBy && WarrantyUntil == warrantyUntil)
        {
            return false;
        }

        ReturnBy = returnBy;
        WarrantyUntil = warrantyUntil;

        return true;
    }
}
