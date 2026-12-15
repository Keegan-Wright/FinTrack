namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// What a bulk change does to each transaction, see <see cref="ChangeTransactions"/>.
/// </summary>
public enum BulkChange
{
    /// <summary>
    /// Adds <see cref="ChangeTransactions.TagIds"/>.
    /// </summary>
    AddTags = 0,

    /// <summary>
    /// Takes off <see cref="ChangeTransactions.TagIds"/>.
    /// </summary>
    RemoveTags = 1,

    /// <summary>
    /// Marks each as a transfer.
    /// </summary>
    MarkAsTransfer = 2,

    /// <summary>
    /// Marks each as not a transfer, so it counts as income or spending.
    /// </summary>
    MarkNotATransfer = 3,

    /// <summary>
    /// Says each pays <see cref="ChangeTransactions.BillId"/>, or no bill.
    /// </summary>
    PayBill = 4,

    /// <summary>
    /// Says each pays off <see cref="ChangeTransactions.DebtId"/>, or no debt.
    /// </summary>
    PayDebt = 5,

    /// <summary>
    /// Expects each payment's whole amount back from <see cref="ChangeTransactions.From"/>.
    /// </summary>
    ExpectMoneyBack = 6,

    /// <summary>
    /// Says each paid money into <see cref="ChangeTransactions.AssetId"/> or took it out, or is for no asset.
    /// </summary>
    PayIntoAsset = 7,

    /// <summary>
    /// Says each belongs to <see cref="ChangeTransactions.HouseholdMemberId"/>, or to the household as a whole.
    /// </summary>
    BelongTo = 8
}
