using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// What the one-off budgets that keep their spending out of monthly budgets take out of a monthly budget, see
/// <see cref="OneOffBudgetDetails.KeepsOutOfMonthly"/>. A one-off covering a transaction on a day it counts takes all
/// of it, or only the parts carrying its tags when the transaction is split and the one-off has tags.
/// </summary>
public sealed class OneOffBudgetKeepOut
{
    private readonly List<Budget> _keepingOut;

    /// <param name="budgets">The budgets, only the one-offs keeping their spending out are used.</param>
    public OneOffBudgetKeepOut(IEnumerable<Budget> budgets)
    {
        ArgumentNullException.ThrowIfNull(budgets);

        _keepingOut = budgets
            .Where(static x => x.IsOneOff && x.OneOff.KeepsOutOfMonthly && !x.CoversNothing)
            .ToList();
    }

    /// <summary>
    /// None kept out.
    /// </summary>
    public static OneOffBudgetKeepOut None { get; } = new([]);

    /// <summary>
    /// How much of <paramref name="transaction"/> counts towards <paramref name="monthly"/> once what's kept out is
    /// taken off, see <see cref="Budget.AmountOf(BankTransaction, Guid)"/>.
    /// </summary>
    /// <param name="monthly">A monthly budget.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="countsOnAccountId">The account it counts as being on.</param>
    /// <param name="day">The day it was, where the user is.</param>
    public decimal AmountFor(Budget monthly, BankTransaction transaction, Guid countsOnAccountId, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(monthly);
        ArgumentNullException.ThrowIfNull(transaction);

        decimal amount = monthly.AmountOf(transaction, countsOnAccountId);

        if (amount == 0)
        {
            return 0;
        }

        List<Budget> covering = _keepingOut
            .Where(x => x.CountsOn(day) && x.Covers(transaction, countsOnAccountId))
            .ToList();

        if (covering.Count == 0)
        {
            return amount;
        }

        if (!transaction.IsSplit || covering.Exists(static x => x.TagIds.Count == 0))
        {
            return 0;
        }

        // Only the parts carrying one of their tags go, and of those only what the monthly budget counted
        HashSet<Guid> keptTags = covering.SelectMany(static x => x.TagIds).ToHashSet();

        if (monthly.TagIds.Count > 0)
        {
            keptTags.IntersectWith(monthly.TagIds);
        }

        return amount - transaction.AmountUnder(keptTags);
    }
}
