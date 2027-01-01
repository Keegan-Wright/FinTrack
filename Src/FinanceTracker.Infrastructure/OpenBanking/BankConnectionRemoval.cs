using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Domain.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Removes a bank connection and everything that came from it. The database takes its accounts and what hangs off
/// them, transactions, balances, bills, standing orders, direct debits, joint accounts, imports and documents. This
/// clears what only points at them by id, payday allocations, savings goals, shares, money owed and settle up.
/// </summary>
internal static class BankConnectionRemoval
{
    /// <summary>
    /// Marks <paramref name="connection"/> and what points at its accounts and transactions for removal or change,
    /// to be saved together.
    /// </summary>
    /// <param name="context">The context it's tracked in.</param>
    /// <param name="connection">The connection.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Its documents, whose files go once it's saved, and the transfers' other halves left behind.</returns>
    public static async Task<RemovedBankData> RemoveAsync(FinanceTrackerContext context, BankConnection connection,
        CancellationToken cancellationToken)
    {
        List<BankAccount> accounts = await context.BankAccounts
            .Where(x => x.ConnectionId == connection.Id)
            .ToListAsync(cancellationToken);

        List<Guid> accountIds = accounts.Select(static x => x.Id).ToList();

        List<BankTransaction> transactions = await context.BankTransactions.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        List<Guid> transactionIds = transactions.Select(static x => x.Id).ToList();
        HashSet<Guid> removing = transactionIds.ToHashSet();

        // Their other halves stay, and are matched again once these are gone
        List<Guid> partners = transactions
            .Select(static x => x.Transfer?.PartnerTransactionId)
            .OfType<Guid>()
            .Where(x => !removing.Contains(x))
            .Distinct()
            .ToList();

        List<Guid> documentIds = await context.Documents
            .Where(x => x.TransactionId != null && transactionIds.Contains(x.TransactionId.Value))
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken);

        await ForgetAccountsAsync(context, accounts, cancellationToken);
        await ForgetTransactionsAsync(context, transactionIds, cancellationToken);

        context.BankConnections.Remove(connection);

        return new RemovedBankData(accountIds.Count, transactionIds.Count, documentIds, partners);
    }

    /// <summary>
    /// Clears what points at the accounts. Payday allocations into them go, ones moved in from them share out all money
    /// in instead, savings goals tracking them keep their last balance typed in, and shares of them go.
    /// </summary>
    /// <param name="context">The context to change through.</param>
    /// <param name="accounts">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task ForgetAccountsAsync(FinanceTrackerContext context, List<BankAccount> accounts,
        CancellationToken cancellationToken)
    {
        List<Guid> accountIds = accounts.Select(static x => x.Id).ToList();

        List<PaydayAllocation> allocations = await context.PaydayAllocations
            .Where(x => accountIds.Contains(x.AccountId) ||
                        (x.FromAccountId != null && accountIds.Contains(x.FromAccountId.Value)))
            .ToListAsync(cancellationToken);

        foreach (PaydayAllocation allocation in allocations)
        {
            if (accountIds.Contains(allocation.AccountId))
            {
                context.PaydayAllocations.Remove(allocation);
                continue;
            }

            // What it was moved in from is gone, so it shares out whatever arrives
            allocation.ChangeSource(allocation.AccountId, AllocationBasis.AllMoneyIn, null);
        }

        // Who's paid into which account is inside each allocation's JSON, so every one is looked at
        foreach (PaydayAllocation allocation in await context.PaydayAllocations.ToListAsync(cancellationToken))
        {
            allocation.ForgetPayAccounts(accountIds);
            allocation.ForgetRestAccount(accountIds);
        }

        List<SavingsGoal> goals = await context.SavingsGoals
            .Where(x => x.AccountId != null && accountIds.Contains(x.AccountId.Value))
            .ToListAsync(cancellationToken);

        foreach (SavingsGoal goal in goals)
        {
            BankAccount account = accounts.Single(x => x.Id == goal.AccountId);
            goal.TrackManually(Math.Max(0, account.Balance?.Current ?? goal.Saved));
        }

        List<Share> shares = await context.Shares
            .Where(x => x.ItemType == ShareItemType.BankAccount && accountIds.Contains(x.ItemId))
            .ToListAsync(cancellationToken);

        context.Shares.RemoveRange(shares);
    }

    /// <summary>
    /// Clears what points at the transactions. Money owed for a payment among them goes, and money that came back
    /// in one of them stays back. Settlements paid by one stand without it, and dismissed payments among them go.
    /// </summary>
    /// <param name="context">The context to change through.</param>
    /// <param name="transactionIds">The transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task ForgetTransactionsAsync(FinanceTrackerContext context, List<Guid> transactionIds,
        CancellationToken cancellationToken)
    {
        List<ExpectedMoney> owed = await context.ExpectedMoney
            .Where(x => transactionIds.Contains(x.TransactionId) ||
                        (x.BackTransactionId != null && transactionIds.Contains(x.BackTransactionId.Value)))
            .ToListAsync(cancellationToken);

        foreach (ExpectedMoney money in owed)
        {
            if (transactionIds.Contains(money.TransactionId))
            {
                context.ExpectedMoney.Remove(money);
                continue;
            }

            money.TickedOff(money.BackOn!.Value);
        }

        List<Settlement> settlements = await context.Settlements
            .Where(x => x.TransactionId != null && transactionIds.Contains(x.TransactionId.Value))
            .ToListAsync(cancellationToken);

        foreach (Settlement settlement in settlements)
        {
            settlement.ForgetPayment();
        }

        List<DismissedSettlementPayment> dismissed = await context.DismissedSettlementPayments
            .Where(x => transactionIds.Contains(x.TransactionId))
            .ToListAsync(cancellationToken);

        context.DismissedSettlementPayments.RemoveRange(dismissed);
    }
}
