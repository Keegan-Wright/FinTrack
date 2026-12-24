#if DEBUG
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.PayPeriods;
using Microsoft.EntityFrameworkCore;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;

namespace FinanceTracker.Infrastructure.Budgets;

// The Debug page's test carry-over budget, debug builds only, see TestCarryOverBudget
public partial class BudgetsService
{
    /// <inheritdoc/>
    public async Task<Budget> AddTestCarryOverBudgetAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own account with the most transactions, so the budget has spending in its finished months
        Guid? accountId = await context.BankTransactions.OwnedBy(UserId)
            .GroupBy(static x => x.AccountId)
            .OrderByDescending(static x => x.Count())
            .Select(static x => (Guid?)x.Key)
            .FirstOrDefaultAsync(cancellationToken);

        if (accountId is null)
        {
            throw new DomainRuleException("There are no transactions of your own for a test budget to count.");
        }

        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);
        BudgetMonth current = BudgetCalculator.MonthOf(today, calendar);
        BudgetMonth from = BudgetMonth.Of(current.FirstDay.AddMonths(-TestCarryOverBudget.MonthsBack));

        DomainBudget budget = new(UserId, TestCarryOverBudget.Name, [], [accountId.Value],
            TestCarryOverBudget.MonthlyLimit, from, DomainRolloverMode.CarryUnderspend);

        context.Budgets.Add(budget);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "created", "test budget", budget.Id);

        return await GetBudgetAsync(budget.Id, cancellationToken);
    }
}
#endif
