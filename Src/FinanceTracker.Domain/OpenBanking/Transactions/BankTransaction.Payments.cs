using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// The bill, debt or asset it pays.
public sealed partial class BankTransaction
{
    /// <summary>
    /// Whether this pays a <see cref="Bill"/>, null until something decides.
    /// </summary>
    public BillPayment? BillPayment { get; private set; }

    /// <summary>
    /// Whether this pays off a <see cref="Debt"/>, null until a rule or the user decides.
    /// </summary>
    public DebtPayment? DebtPayment { get; private set; }

    /// <summary>
    /// Whether this is money paid into an <see cref="Asset"/> or taken out of one, null until a rule or the user
    /// decides.
    /// </summary>
    public AssetPayment? AssetPayment { get; private set; }

    /// <summary>
    /// Whether this pays <paramref name="billId"/>.
    /// </summary>
    /// <param name="billId">The bill to check.</param>
    public bool PaysBill(Guid billId) => BillPayment?.BillId == billId;

    /// <summary>
    /// Records <paramref name="payment"/> unless a source with higher precedence has already decided.
    /// </summary>
    /// <param name="payment">The decision.</param>
    /// <returns>Whether it was recorded.</returns>
    public bool DecideBillPayment(BillPayment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (BillPayment is not null && BillPayment.Source > payment.Source)
        {
            return false;
        }

        BillPayment = payment;

        return true;
    }

    /// <summary>
    /// Removes the decision if <paramref name="source"/> or a lower one made it.
    /// </summary>
    /// <param name="source">Who's clearing it.</param>
    /// <returns>Whether there was a decision to remove.</returns>
    public bool ClearBillPayment(DecisionSource source)
    {
        if (BillPayment is null || BillPayment.Source > source)
        {
            return false;
        }

        BillPayment = null;

        return true;
    }

    /// <summary>
    /// The user says this pays <paramref name="bill"/>, which matching and rules then leave alone.
    /// </summary>
    /// <param name="bill">The bill it pays.</param>
    /// <param name="by">Who says so, the owner or someone they let change it. Only their own bills can be paid, or
    /// one shared with them.</param>
    /// <param name="decidedAt">When they said so.</param>
    /// <param name="sharedWithThem">Whether the bill is shared with <paramref name="by"/>.</param>
    /// <exception cref="InvalidOperationException">The bill is neither <paramref name="by"/>'s nor shared with them.
    /// </exception>
    /// <remarks>On another person's transaction, only <paramref name="by"/>'s own or the owner's, see
    /// <see cref="EnsureEitherOfTheirs"/>.</remarks>
    public void PayBill(Bill bill, Guid by, DateTime decidedAt, bool sharedWithThem = false)
    {
        ArgumentNullException.ThrowIfNull(bill);

        if (bill.UserId != by && !sharedWithThem)
        {
            throw new DomainRuleException("Cannot pay another user's bill with this transaction.");
        }

        EnsureEitherOfTheirs(bill.UserId, by, "bill");

        BillPayment = new BillPayment(bill.Id, DecisionSource.User, decidedAt);
    }

    /// <summary>
    /// Drops the payment of a bill being deleted, whoever decided it, so the transaction pays nothing until matched
    /// again.
    /// </summary>
    /// <param name="billId">The bill being deleted.</param>
    /// <returns>Whether it paid the bill.</returns>
    public bool RemoveDeletedBill(Guid billId)
    {
        if (!PaysBill(billId))
        {
            return false;
        }

        BillPayment = null;

        return true;
    }

    /// <summary>
    /// The user says this pays no bill, which matching and rules then leave alone.
    /// </summary>
    /// <param name="decidedAt">When they said so.</param>
    public void PayNoBill(DateTime decidedAt) => BillPayment = new BillPayment(null, DecisionSource.User, decidedAt);

    /// <summary>
    /// Whether this pays off <paramref name="debtId"/>.
    /// </summary>
    /// <param name="debtId">The debt to check.</param>
    public bool PaysDebt(Guid debtId) => DebtPayment?.DebtId == debtId;

    /// <summary>
    /// The user says this pays off <paramref name="debt"/>, which rules then leave alone.
    /// </summary>
    /// <param name="debt">The debt it pays off.</param>
    /// <param name="by">Who says so, the owner or someone they let change it. Only their own debts can be paid, or
    /// one shared with them.</param>
    /// <param name="decidedAt">When they said so.</param>
    /// <param name="sharedWithThem">Whether the debt is shared with <paramref name="by"/>.</param>
    /// <exception cref="InvalidOperationException">The debt is neither <paramref name="by"/>'s nor shared with them.
    /// </exception>
    public void PayDebt(Debt debt, Guid by, DateTime decidedAt, bool sharedWithThem = false)
    {
        ArgumentNullException.ThrowIfNull(debt);

        if (debt.UserId != by && !sharedWithThem)
        {
            throw new DomainRuleException("Cannot pay another user's debt with this transaction.");
        }

        EnsureEitherOfTheirs(debt.UserId, by, "debt");

        DebtPayment = new DebtPayment(debt.Id, DecisionSource.User, decidedAt);
    }

    /// <summary>
    /// The user says this pays off no debt, which rules then leave alone.
    /// </summary>
    /// <param name="decidedAt">When they said so.</param>
    public void PayNoDebt(DateTime decidedAt) => DebtPayment = new DebtPayment(null, DecisionSource.User, decidedAt);

    /// <summary>
    /// Drops the payment of a debt being deleted, whoever decided it.
    /// </summary>
    /// <param name="debtId">The debt being deleted.</param>
    /// <returns>Whether it paid the debt.</returns>
    public bool RemoveDeletedDebt(Guid debtId)
    {
        if (!PaysDebt(debtId))
        {
            return false;
        }

        DebtPayment = null;

        return true;
    }

    /// <summary>
    /// Whether this is money paid into <paramref name="assetId"/> or taken out of it.
    /// </summary>
    /// <param name="assetId">The asset to check.</param>
    public bool PaysIntoAsset(Guid assetId) => AssetPayment?.AssetId == assetId;

    /// <summary>
    /// The user says this is money paid into <paramref name="asset"/> or taken out of it, or a cost of owning it,
    /// which rules then leave alone. Either replaces the other.
    /// </summary>
    /// <param name="asset">The asset.</param>
    /// <param name="by">Who says so, the owner or someone they let change it. Only their own assets can be used, or
    /// one shared with them.</param>
    /// <param name="decidedAt">When they said so.</param>
    /// <param name="sharedWithThem">Whether the asset is shared with <paramref name="by"/>.</param>
    /// <param name="kind">Whether it changes the asset's value or is a cost of owning it.</param>
    /// <exception cref="DomainRuleException">The asset is neither <paramref name="by"/>'s nor shared with them.
    /// </exception>
    public void PayIntoAsset(Asset asset, Guid by, DateTime decidedAt, bool sharedWithThem = false,
        AssetLinkKind kind = AssetLinkKind.Value)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.UserId != by && !sharedWithThem)
        {
            throw new DomainRuleException("Cannot link another user's asset to this transaction.");
        }

        EnsureEitherOfTheirs(asset.UserId, by, "asset");

        AssetPayment = new AssetPayment(asset.Id, DecisionSource.User, decidedAt, Kind: kind);
    }

    /// <summary>
    /// The user says this is for no asset, which rules then leave alone.
    /// </summary>
    /// <param name="decidedAt">When they said so.</param>
    public void PayIntoNoAsset(DateTime decidedAt) =>
        AssetPayment = new AssetPayment(null, DecisionSource.User, decidedAt);

    /// <summary>
    /// Drops the link to an asset being deleted, whoever decided it.
    /// </summary>
    /// <param name="assetId">The asset being deleted.</param>
    /// <returns>Whether it was linked to the asset.</returns>
    public bool RemoveDeletedAsset(Guid assetId)
    {
        if (!PaysIntoAsset(assetId))
        {
            return false;
        }

        AssetPayment = null;

        return true;
    }
}
