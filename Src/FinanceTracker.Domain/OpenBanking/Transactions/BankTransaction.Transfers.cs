using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// Whether it moved money between the user's own accounts, and whether it fills a joint account's gap.
public sealed partial class BankTransaction
{
    /// <summary>
    /// Whether it's on the hidden copy of a joint account and stands in for the shown copy, in a stretch the shown copy
    /// missed while its connection lapsed, see <see cref="Sharing.JointAccount.Gaps"/>.
    /// </summary>
    public bool FillsJointGap { get; private set; }

    /// <summary>
    /// Whether this is money moved between the user's own accounts, null until something decides.
    /// </summary>
    public TransferInfo? Transfer { get; private set; }

    /// <summary>
    /// Sets whether it fills a joint account's gap, see <see cref="FillsJointGap"/>.
    /// </summary>
    /// <param name="fills">Whether it fills the gap.</param>
    /// <returns>Whether that changed.</returns>
    public bool MarkFillsJointGap(bool fills)
    {
        if (FillsJointGap == fills)
        {
            return false;
        }

        FillsJointGap = fills;

        return true;
    }

    /// <summary>
    /// Records <paramref name="transfer"/> unless a source with higher precedence has already decided.
    /// </summary>
    /// <param name="transfer">The decision.</param>
    /// <returns>Whether it was recorded.</returns>
    public bool DecideTransfer(TransferInfo transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        if (transfer.PartnerTransactionId == Id)
        {
            throw new DomainRuleException($"Transaction {Id} cannot be its own transfer partner.");
        }

        if (Transfer is not null && Transfer.Source > transfer.Source)
        {
            return false;
        }

        Transfer = transfer;

        return true;
    }

    /// <summary>
    /// Removes the decision if <paramref name="source"/> or a lower one made it, so the transaction counts again.
    /// </summary>
    /// <param name="source">Who's clearing it.</param>
    /// <returns>Whether there was a decision to remove.</returns>
    public bool ClearTransfer(DecisionSource source)
    {
        if (Transfer is null || Transfer.Source > source)
        {
            return false;
        }

        Transfer = null;

        return true;
    }

    /// <summary>
    /// The user says this is a transfer, keeping any partner already found e.g. when confirming a match.
    /// </summary>
    /// <param name="decidedAt">When they said so.</param>
    public void MarkAsTransfer(DateTime decidedAt) =>
        Transfer = new TransferInfo(TransferDecision.Transfer, DecisionSource.User, Transfer?.Reason,
            Transfer?.PartnerTransactionId, Transfer?.PartnerAccountId, Transfer?.PartnerHouseholdMemberId, decidedAt);

    /// <summary>
    /// The user says this counts as income or spending, which the matcher then leaves alone.
    /// </summary>
    /// <param name="decidedAt">When they said so.</param>
    public void MarkNotATransfer(DateTime decidedAt) =>
        Transfer = new TransferInfo(TransferDecision.NotATransfer, DecisionSource.User, null, null, null, null,
            decidedAt);
}
