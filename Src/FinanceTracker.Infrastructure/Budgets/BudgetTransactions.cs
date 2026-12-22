using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// The transactions budgets count, read only for the days they need.
/// </summary>
internal static class BudgetTransactions
{
    /// <summary>
    /// <paramref name="source"/>'s transactions in any of <paramref name="days"/>, a day either side for time zones.
    /// Dates are encrypted, so this narrows by their day index. Only those in the app's currency, as limits are in it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="source">Whose transactions, the budget's owner.</param>
    /// <param name="days">The days needed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<List<BankTransaction>> LoadAsync(FinanceTrackerContext context,
        IQueryable<BankTransaction> source, List<DaysToLoad> days, CancellationToken cancellationToken)
    {
        // The days either side can be in two ranges, so each transaction is kept once
        Dictionary<Guid, BankTransaction> transactions = [];

        foreach (DaysToLoad range in days)
        {
            DateTime from = range.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
            DateTime to = range.End.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(2);

            List<BankTransaction> inRange = await source
                .WhereEncryptedDayBetween(x => x.OccurredAt, from, to, context)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            foreach (BankTransaction transaction in inRange)
            {
                transactions.TryAdd(transaction.Id, transaction);
            }
        }

        return
        [
            .. transactions.Values.Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
        ];
    }

    /// <summary>
    /// The days monthly budgets need for <paramref name="target"/>, from the start of the earliest carrying budget's
    /// first period, see <see cref="FirstMonthNeeded"/>, to the end of the month's.
    /// </summary>
    /// <param name="running">The budgets running.</param>
    /// <param name="target">The month to work out.</param>
    /// <param name="calendar">The user's periods.</param>
    internal static List<DaysToLoad> DaysNeeded(List<DomainBudget> running, BudgetMonth target, PayCalendar calendar)
    {
        BudgetMonth first = FirstMonthNeeded(running, target);
        DateOnly start = calendar.Named(first.Year, first.Month).Start;
        DateOnly end = calendar.Named(target.Year, target.Month).End;

        return [new DaysToLoad(start, end)];
    }

    /// <summary>
    /// The days <paramref name="oneOffs"/> count up to today, those that overlap joined, so the months between two
    /// trips aren't read.
    /// </summary>
    /// <param name="oneOffs">The one-off budgets.</param>
    /// <param name="today">Today where the user is.</param>
    internal static List<DaysToLoad> DaysCounted(List<DomainBudget> oneOffs, DateOnly today)
    {
        List<DaysToLoad> days = [];

        foreach (OneOffBudgetDetails oneOff in oneOffs.Select(static x => x.OneOff!).OrderBy(static x => x.CountsFrom))
        {
            if (oneOff.CountsFrom > today)
            {
                continue;
            }

            DateOnly end = oneOff.EndsOn < today ? oneOff.EndsOn : today;

            if (days.Count == 0 || oneOff.CountsFrom > days[^1].End)
            {
                days.Add(new DaysToLoad(oneOff.CountsFrom, end));
                continue;
            }

            if (end > days[^1].End)
            {
                days[^1] = days[^1] with { End = end };
            }
        }

        return days;
    }

    /// <summary>
    /// The first month whose spending <paramref name="target"/> needs. A budget carrying what's left over needs every
    /// month from its first, one that starts afresh each month only <paramref name="target"/>, so years of history
    /// aren't read for it.
    /// </summary>
    /// <param name="running">The budgets running.</param>
    /// <param name="target">The month to work out.</param>
    private static BudgetMonth FirstMonthNeeded(List<DomainBudget> running, BudgetMonth target)
    {
        BudgetMonth first = target;

        foreach (DomainBudget budget in running)
        {
            if (budget.RolloverMode != DomainRolloverMode.None && budget.FirstMonth < first)
            {
                first = budget.FirstMonth;
            }
        }

        return first;
    }

    /// <summary>
    /// The user's own transactions.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    internal static IQueryable<BankTransaction> Own(FinanceTrackerContext context, Guid userId) =>
        context.BankTransactions.OwnedBy(userId);

    /// <summary>
    /// The transactions each of <paramref name="running"/> counts, by budget. The user's own for their own tag
    /// budget. A household budget's, or one covering accounts, from every account its owner sees, the same for whoever
    /// looks, so a joint account shared with them counts.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="running">The budgets to work out.</param>
    /// <param name="sharing">How each budget is shared.</param>
    /// <param name="daysFor">The days some of them need between them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<Dictionary<Guid, BudgetSpending>> SpendingAsync(FinanceTrackerContext context,
        Guid userId, List<VisibleItem<DomainBudget>> running, Dictionary<Guid, BudgetSharing> sharing,
        Func<List<DomainBudget>, List<DaysToLoad>> daysFor, CancellationToken cancellationToken)
    {
        Dictionary<Guid, BudgetSpending> spending = [];

        List<DomainBudget> ownOnly = running
            .Where(x => CountsOwnSpendingOnly(x.Item, sharing[x.Item.Id]))
            .Select(static x => x.Item)
            .ToList();

        if (ownOnly.Count > 0)
        {
            List<BankTransaction> own = await LoadAsync(context, Own(context, userId), daysFor(ownOnly),
                cancellationToken);

            foreach (DomainBudget budget in ownOnly)
            {
                spending[budget.Id] = new BudgetSpending(own, new Dictionary<Guid, Guid>());
            }
        }

        foreach (IGrouping<Guid, DomainBudget> owner in running

                     .Where(x => !CountsOwnSpendingOnly(x.Item, sharing[x.Item.Id]))
                     .Select(static x => x.Item)
                     .GroupBy(static x => x.UserId))
        {
            AccountsInView ownersView = await AccountScope.ResolveAllForAsync(context, owner.Key, cancellationToken);

            List<DomainBudget> budgets = owner.ToList();

            List<BankTransaction> inView = await LoadAsync(context, context.BankTransactions.InView(ownersView),
                daysFor(budgets), cancellationToken);

            foreach (DomainBudget budget in budgets)
            {
                spending[budget.Id] = new BudgetSpending(inView, ownersView.FillingAccounts);
            }
        }

        return spending;
    }

    /// <summary>
    /// Whether <paramref name="budget"/> counts only its owner's own transactions, their own tag budget, unshared.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="sharing">How it's shared.</param>
    private static bool CountsOwnSpendingOnly(DomainBudget budget, BudgetSharing sharing) =>
        !sharing.IsHousehold && budget.AccountIds.Count == 0;
}
