using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.SavingsGoals;

namespace FinanceTracker.Infrastructure.Health;

/// <summary>
/// How much a transaction saves, for the savings rate. Money moved into savings accounts counts, by the savings
/// account's side, and money put into goals that track tags when it isn't moved to or from a savings account, so
/// nothing is counted twice. A typed in
/// goal isn't money moved, and a goal on a savings account is already in it.
/// </summary>
internal static class SavedAmounts
{
    /// <summary>
    /// What <paramref name="transaction"/> moves into savings accounts, less than 0 for money taken out. A transfer
    /// counts by its half on the savings account, whoever marked it a transfer and whether or not its other half was
    /// found, so each counts once. Savings accounts are always connected, so that half is always there. A move between
    /// two savings accounts counts as nothing.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="savingsAccountIds">The accounts that count as savings.</param>
    public static decimal IntoSavingsAccounts(ITransactionFacts transaction, IReadOnlySet<Guid> savingsAccountIds)
    {
        if (transaction.Transfer is not { Decision: TransferDecision.Transfer } transfer ||
            !savingsAccountIds.Contains(transaction.AccountId))
        {
            return 0m;
        }

        if (transfer.PartnerAccountId is { } partner && savingsAccountIds.Contains(partner))
        {
            return 0m;
        }

        return transaction.Amount;
    }

    /// <summary>
    /// What each transaction puts into <paramref name="goal"/>, by id, when it tracks tags and the money doesn't go
    /// to or from a savings account. When both halves of a transfer are tagged only the half going the goal's way
    /// counts, as for the goal itself.
    /// </summary>
    /// <param name="goal">The goal.</param>
    /// <param name="transactions">The transactions.</param>
    /// <param name="savingsAccountIds">The accounts that count as savings.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static Dictionary<Guid,
        decimal> IntoGoal(SavingsGoal goal, IReadOnlyCollection<ITransactionFacts> transactions,
        IReadOnlySet<Guid> savingsAccountIds, TimeZoneInfo timeZone)
    {
        if (goal.Source != SavingsGoalSource.Tags)
        {
            return [];
        }

        List<ITransactionFacts> tagged = transactions.Where(x => goal.Counts(x, timeZone)).ToList();
        HashSet<Guid> taggedIds = tagged.Select(static x => x.Id).ToHashSet();

        Dictionary<Guid, decimal> saved = [];

        foreach (ITransactionFacts transaction in tagged)
        {
            if (TouchesSavings(transaction, savingsAccountIds) || IsOtherHalf(goal, transaction, taggedIds))
            {
                continue;
            }

            decimal amount = AmountUnder(transaction, goal.TagIds);

            if (goal.Direction == SavingsDirection.MoneyOut)
            {
                amount = -amount;
            }

            saved[transaction.Id] = amount;
        }

        return saved;
    }

    /// <summary>
    /// Whether the money went to or from a savings account, so it's counted there already.
    /// </summary>
    private static bool TouchesSavings(ITransactionFacts transaction, IReadOnlySet<Guid> savingsAccountIds)
    {
        if (savingsAccountIds.Contains(transaction.AccountId))
        {
            return true;
        }

        return transaction.Transfer?.PartnerAccountId is { } partner && savingsAccountIds.Contains(partner);
    }

    /// <summary>
    /// The half of a transfer whose other half is tagged too that goes against the goal's direction.
    /// </summary>
    private static bool IsOtherHalf(SavingsGoal goal, ITransactionFacts transaction, HashSet<Guid> taggedIds)
    {
        if (transaction.Transfer?.PartnerTransactionId is not { } partnerId || !taggedIds.Contains(partnerId))
        {
            return false;
        }

        if (goal.Direction == SavingsDirection.MoneyOut)
        {
            return transaction.Amount > 0;
        }

        return transaction.Amount < 0;
    }

    /// <summary>
    /// The transaction's amount, or for a split one only its parts with one of the tags.
    /// </summary>
    private static decimal AmountUnder(ITransactionFacts transaction, IReadOnlyCollection<Guid> tagIds)
    {
        if (!transaction.IsSplit)
        {
            return transaction.Amount;
        }

        return transaction.Splits
            .Where(x => x.TagId is { } tagId && tagIds.Contains(tagId))
            .Sum(static x => x.Amount);
    }
}
