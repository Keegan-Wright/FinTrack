namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// Something that adds to, or takes from, what's owed between the user and a household member.
/// </summary>
/// <param name="Kind">What it is, from the user's side.</param>
/// <param name="Amount">How much, more than 0.</param>
/// <param name="On">The day.</param>
/// <param name="Description">What the bank called the payment, null for a settlement by hand.</param>
/// <param name="Note">The note on the part or settlement, null for none.</param>
/// <param name="TransactionId">The payment, null for a settlement by hand or one from the other side.</param>
/// <param name="SettlementId">The settlement, null for a shared part.</param>
/// <param name="FromTheirSide">Whether it's the linked user's, seen from their side, so it can't be changed here.
/// </param>
/// <param name="Automatic">Whether FinTrack recorded the settlement.</param>
public sealed record SettleUpEntry(SettleUpEntryKind Kind, decimal Amount, DateOnly On, string? Description,
    string? Note, Guid? TransactionId, Guid? SettlementId, bool FromTheirSide, bool Automatic = false)
{
    /// <summary>
    /// What it does to the balance, more than 0 when it's more the member owes the user.
    /// </summary>
    public decimal Effect => Kind switch
    {
        SettleUpEntryKind.YouShared => Amount,
        SettleUpEntryKind.TheyShared => -Amount,
        SettleUpEntryKind.TheyPaid => -Amount,
        SettleUpEntryKind.YouPaid => Amount,
        _ => throw new InvalidOperationException($"Unknown kind {Kind}.")
    };

    /// <summary>
    /// The same entry seen from the other person's side, the kinds swapped.
    /// </summary>
    public SettleUpEntry Mirrored() => this with
    {
        Kind = Kind switch
        {
            SettleUpEntryKind.YouShared => SettleUpEntryKind.TheyShared,
            SettleUpEntryKind.TheyShared => SettleUpEntryKind.YouShared,
            SettleUpEntryKind.TheyPaid => SettleUpEntryKind.YouPaid,
            SettleUpEntryKind.YouPaid => SettleUpEntryKind.TheyPaid,
            _ => throw new InvalidOperationException($"Unknown kind {Kind}.")
        },
        TransactionId = null,
        FromTheirSide = !FromTheirSide
    };
}
