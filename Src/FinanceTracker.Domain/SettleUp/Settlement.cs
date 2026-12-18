using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// Money that settled some of what's owed between the user and a household member, e.g. Sam paying back £50.
/// Recording it moves no money, it says what already happened, from a payment FinTrack saw or by hand for cash.
/// </summary>
public sealed class Settlement : AggregateRoot
{
    /// <summary>
    /// The longest a note can be.
    /// </summary>
    public const int MaxNoteLength = 200;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private Settlement()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">Who recorded it, whose household member it's with.</param>
    /// <param name="householdMemberId">The household member it's with.</param>
    /// <param name="direction">Which way the money went.</param>
    /// <param name="amount">How much, more than 0.</param>
    /// <param name="settledOn">The day it was paid.</param>
    /// <param name="transactionId">The payment that settled it, null when it was cash or another way.</param>
    /// <param name="note">What it was, null for nothing.</param>
    /// <param name="automatic">Whether FinTrack recorded it, the payment being exactly what was owed.</param>
    /// <exception cref="ArgumentOutOfRangeException">The amount isn't more than 0.</exception>
    /// <exception cref="ArgumentException">The note is too long.</exception>
    public Settlement(Guid userId, Guid householdMemberId, SettlementDirection direction, decimal amount,
        DateOnly settledOn, Guid? transactionId, string? note, bool automatic) : base(userId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(householdMemberId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        if (note?.Length > MaxNoteLength)
        {
            throw new ArgumentException($"Keep the note to {MaxNoteLength} characters.", nameof(note));
        }

        HouseholdMemberId = householdMemberId;
        Direction = direction;
        Amount = amount;
        SettledOn = settledOn;
        TransactionId = transactionId;
        Note = note;
        Automatic = automatic;
    }

    /// <summary>
    /// The household member it's with.
    /// </summary>
    public Guid HouseholdMemberId { get; private set; }

    /// <summary>
    /// Which way the money went.
    /// </summary>
    public SettlementDirection Direction { get; private set; }

    /// <summary>
    /// How much, more than 0.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// The day it was paid.
    /// </summary>
    public DateOnly SettledOn { get; private set; }

    /// <summary>
    /// The payment that settled it, null when it was cash or another way.
    /// </summary>
    public Guid? TransactionId { get; private set; }

    /// <summary>
    /// What it was, null for nothing.
    /// </summary>
    public string? Note { get; private set; }

    /// <summary>
    /// Whether FinTrack recorded it, the payment being exactly what was owed.
    /// </summary>
    public bool Automatic { get; private set; }

    /// <summary>
    /// The payment that settled it is gone, as its bank was removed. The settlement stands, paid another way as far
    /// as FinTrack can tell.
    /// </summary>
    public void ForgetPayment() => TransactionId = null;
}
