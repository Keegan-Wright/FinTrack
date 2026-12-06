using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// A month's money in and its amounts in each group, added up as transactions come, see <see cref="TagGroupSums"/>.
/// </summary>
internal sealed class MonthSums
{
    /// <summary>
    /// Money in, leaving out transfers.
    /// </summary>
    public decimal MoneyIn { get; private set; }

    /// <summary>
    /// The needs amounts added up, negative is money out.
    /// </summary>
    public decimal Needs { get; private set; }

    /// <summary>
    /// The wants amounts added up, negative is money out.
    /// </summary>
    public decimal Wants { get; private set; }

    /// <summary>
    /// The savings amounts added up, negative is money out.
    /// </summary>
    public decimal Savings { get; private set; }

    /// <summary>
    /// Money out in no group, as a positive amount. Money in with no group is income, so it isn't taken off.
    /// </summary>
    public decimal Other { get; private set; }

    /// <summary>
    /// Adds a transaction.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="amounts">What it adds to each group, see <see cref="TagGroupSums.Of"/>.</param>
    public void Add(ITransactionFacts transaction, IEnumerable<GroupedAmount> amounts)
    {
        if (transaction.CountsAsIncomeOrSpending && !decimal.IsNegative(transaction.Amount))
        {
            MoneyIn += transaction.Amount;
        }

        foreach (GroupedAmount amount in amounts)
        {
            Add(amount);
        }
    }

    /// <param name="amount">A part and its group.</param>
    private void Add(GroupedAmount amount)
    {
        switch (amount.Group)
        {
            case TagGroup.Need:
                Needs += amount.Amount;
                break;
            case TagGroup.Want:
                Wants += amount.Amount;
                break;
            case TagGroup.Savings:
                Savings += amount.Amount;
                break;
            default:
                if (decimal.IsNegative(amount.Amount))
                {
                    Other -= amount.Amount;
                }

                break;
        }
    }
}
