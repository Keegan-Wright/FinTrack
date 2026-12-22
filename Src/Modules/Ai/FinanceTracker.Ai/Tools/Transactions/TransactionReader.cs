using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Transactions;

/// <summary>
/// Cuts transactions down to what a model needs.
/// </summary>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="accounts">The user's accounts by id.</param>
internal sealed class TransactionReader(TimeProvider timeProvider, IReadOnlyDictionary<Guid, AccountInfo> accounts)
{
    /// <summary>
    /// What a model sees of <paramref name="transaction"/>.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public TransactionFound Read(Transaction transaction)
    {
        bool isTransfer = !transaction.CountsAsIncomeOrSpending;

        return new TransactionFound(LocalDay.Of(timeProvider, transaction.TransactionTime), transaction.Description,
            transaction.Amount, transaction.Currency, transaction.AccountName, transaction.Tags.ToList(),
            transaction.Pending, isTransfer)
        {
            Bank = accounts.GetValueOrDefault(transaction.AccountId)?.Bank,
            SharedBy = transaction.SharedBy,
            TransferWith = isTransfer ? TransferWith(transaction.Transfer) : null,
            Bill = transaction.Bill?.BillName,
            Debt = transaction.Debt?.DebtName,
            Splits = SplitsOf(transaction),
            Note = transaction.Note,
            ReturnBy = transaction.ReturnBy,
            WarrantyUntil = transaction.WarrantyUntil,
            BelongsTo = transaction.BelongsToName,
            Imported = transaction.ImportedFrom is not null,
            ImportedFrom = transaction.ImportedFrom?.FileName
        };
    }

    /// <summary>
    /// The account or household member a transfer went to or came from, null when it isn't known.
    /// </summary>
    /// <param name="transfer">The transfer, null when nothing's decided.</param>
    private static string? TransferWith(TransactionTransfer? transfer) =>
        transfer?.PartnerAccountName ?? transfer?.PartnerHouseholdMemberName;

    /// <summary>
    /// The parts a transaction is split into, null when it isn't.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static List<SplitFound>? SplitsOf(Transaction transaction)
    {
        if (transaction.Splits.Count == 0)
        {
            return null;
        }

        return transaction.Splits.ConvertAll(static x => new SplitFound(x.Amount, x.Tag, x.Note));
    }
}
