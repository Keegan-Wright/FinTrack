using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.SettleUp;

namespace FinanceTracker.Infrastructure.SettleUp;

/// <summary>
/// What's owed between the user and one person, as read, see <see cref="SettleUpReader"/>.
/// </summary>
/// <param name="Member">The user's household member for them, null when only the other person keeps it.</param>
/// <param name="Name">Their name.</param>
/// <param name="IsLinked">Whether they're a linked user, who sees the same balance from their side.</param>
/// <param name="Entries">Everything between them, from both sides.</param>
/// <param name="Payments">The payments between them that may settle up, not yet used or dismissed.</param>
internal sealed record SettleUpPersonBook(HouseholdMember? Member, string Name, bool IsLinked,
    List<SettleUpEntry> Entries, List<SettlementPayment> Payments)
{
    /// <summary>
    /// What they owe the user, below 0 when the user owes them.
    /// </summary>
    public decimal Balance => SettleUpBook.Balance(Entries);

    /// <summary>
    /// The payments that may settle the balance, oldest first. None when only the other person keeps it.
    /// </summary>
    public IReadOnlyList<SettlementPayment> Offers =>
        Member is null ? [] : SettleUpBook.Offers(Entries, Payments, IsLinked);
}
